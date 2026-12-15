using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HearthMirror.Objects;
using Hearthstone_Deck_Tracker.Automation;
using Hearthstone_Deck_Tracker.Controls.Overlay.Battlegrounds.Automation;
using HearthWatcher.EventArgs;
using Newtonsoft.Json;

internal static partial class Program
{
	private static DecisionSnapshot Shopping(Guid gameId) => new()
	{
		MatchId = gameId, Turn = 6, Gold = 8, FreeRefreshes = 1,
		Shop = new DecisionShopSnapshot(DecisionShopKind.Regular, new[]
		{
			new DecisionCard { EntityId = 101, CardId = "DEMO_A", Slot = 0, Cost = 3, Keywords = new[] { "嘲讽" } },
			new DecisionCard { EntityId = 102, CardId = "DEMO_A", Slot = 1, Cost = 2 }
		})
	};

	private static void CheckRevisions()
	{
		var session = new DecisionSession(Guid.NewGuid(), 1);
		var state = Shopping(session.GameId);
		var first = session.Observe(state);
		var copy = JsonConvert.DeserializeObject<DecisionSnapshot>(JsonConvert.SerializeObject(state))!;
		Check(ReferenceEquals(first, session.Observe(copy with { CapturedAtUtc = DateTime.UtcNow, LastCombat = "更新" })),
			"Fresh lists, timestamps and simulation summaries must not invalidate advice.");
		SpecialShopChoicesArgs Shop(bool hover, string cardId = "DEMO_A")
			=> new(true, new List<BoardCard> { new(cardId, 101, 1, hover) }, hover ? 1 : 0);
		Check(!Shop(true).Equals(Shop(false)) && Shop(true).HasSameOffers(Shop(false)), "Hover is only a display change.");
		Check(!Shop(true).HasSameOffers(Shop(true, "DEMO_B")), "A card transformation matters even with the same entity ID.");

		var cards = state.Shop.Cards;
		foreach(var changed in new[]
		{
			state with { Gold = 7 }, state with { FreeRefreshes = 0 }, state with { UpgradeCost = 0 },
			state with { Shop = state.Shop with { Cards = new[] { cards[0] with { Cost = 0 }, cards[1] } } },
			state with { Shop = state.Shop with { Cards = cards.Reverse().ToArray() } },
			state with { Shop = state.Shop with { Kind = DecisionShopKind.Timewarp, TimewarpTokens = 2 } },
			state with { Hand = new[] { cards[1] } }, state with { Board = new[] { cards[0] } },
			state with { Powers = new[] { new DecisionPower(cards[0], true) } },
			state with { Offers = cards, ChoiceId = 71 }
		})
		{
			var baseline = session.Observe(state);
			using var request = session.BeginRequest();
			Check(session.TryFinish(request, true) && session.HasAdvice, "Current response is visible.");
			Check(session.Observe(changed).Revision > baseline.Revision && !session.HasAdvice, "Changed position removes published advice.");
		}
	}

	private static void CheckDelayedReplies()
	{
		var session = new DecisionSession(Guid.NewGuid(), 1);
		var state = Shopping(session.GameId);
		var published = new List<string>();
		// Model replies are deliberately allowed to arrive after cancellation.
		async Task Reply(DecisionRequest request, Task<bool> pending, string content)
		{
			var success = await pending;
			if(session.TryFinish(request, success))
				published.Add(success ? content : "error");
		}

		session.Observe(state);
		using var old = session.BeginRequest();
		var late = new TaskCompletionSource<bool>();
		var oldReply = Reply(old, late.Task, "old");
		var refreshed = state with { Shop = state.Shop with { Cards = new[] { state.Shop.Cards[0] with { EntityId = 202 } } } };
		session.Observe(refreshed);
		Check(old.Token.IsCancellationRequested && !session.IsRequesting, "Refresh cancels immediately.");
		using var next = session.BeginRequest();
		Reply(next, Task.FromResult(true), "new").GetAwaiter().GetResult();
		late.SetResult(true);
		oldReply.GetAwaiter().GetResult();
		Check(session.HasAdvice && published.SequenceEqual(new[] { "new" }), "Delayed success cannot overwrite newer advice or replay.");

		using var stopped = session.BeginRequest();
		session.Stop();
		using var retry = session.BeginRequest();
		Check(stopped.Token.IsCancellationRequested && stopped.Id != retry.Id && stopped.Snapshot == retry.Snapshot, "Retry uses a new request ID.");
		Reply(stopped, Task.FromResult(false), "old").GetAwaiter().GetResult();
		Check(session.Owns(retry) && session.IsRequesting && published.Count == 1, "A late error cannot clear the new busy state.");
		session.Observe(state with { ChoiceId = 7, Offers = state.Shop.Cards });
		using var discovery = session.BeginRequest();
		session.Observe(state);
		session.Observe(state with { ChoiceId = 8, Offers = state.Shop.Cards });
		Check(!session.TryFinish(discovery, true) && discovery.Token.IsCancellationRequested, "Consecutive discoveries have distinct owners.");
	}

	private static void CheckTurnTransitions()
	{
		var session = new DecisionSession(Guid.NewGuid(), 1);
		var state = Shopping(session.GameId);
		Check(session.EnterPhase(6, false, true), "First shopping event.");
		session.Observe(state with { Shop = state.Shop with { Cards = state.Shop.Cards.Take(1).ToArray() } });
		session.Observe(state);
		Check(session.AutomaticPending && !session.EnterPhase(6, false), "Loading in batches preserves one pending request.");
		session.Observe(state with { Gold = 5, Hand = new[] { state.Shop.Cards[0] } });
		Check(!session.AutomaticPending, "Buying before the delay expires cancels the automatic request.");
		using var request = session.BeginRequest();
		Check(session.EnterPhase(6, true) && !session.EnterPhase(6, true), "Combat is recorded once independently of simulation.");
		Check(request.Token.IsCancellationRequested && !session.TryFinish(request, true), "No shopping response in combat.");
		session.EnterPhase(7, false, true);
		session.Stop();
		Check(!session.AutomaticPending, "Stopping also prevents delayed automatic advice.");
	}

	private static void CheckReconnect()
	{
		var session = new DecisionSession(Guid.NewGuid(), 123);
		var first = session.Observe(Shopping(session.GameId));
		using var request = session.BeginRequest();
		Check(session.Reconnect(Guid.NewGuid(), 123), "Same server game can resume.");
		var resumed = session.Observe(Shopping(session.GameId));
		Check(resumed.MatchId == first.MatchId && resumed.Revision > first.Revision, "Reconnect retains identity but retires the revision.");
		Check(!session.TryFinish(request, true) && request.Token.IsCancellationRequested, "Ignore pre-reconnect responses.");
		Check(!session.Reconnect(Guid.NewGuid(), 0) && session.Current == null, "An unverified game must start separately.");
	}

	private static void CheckAdvicePanel()
	{
		var panel = new AutomationLogViewModel();
		panel.AddLog("已生成建议");
		panel.SetCurrentAdvice("旧建议");
		Check(panel.HasCurrentAdvice && panel.Entries.Count == 1, "The advice body stays out of history.");
		panel.SetCurrentAdvice(null);
		Check(!panel.HasCurrentAdvice && panel.Entries.Single().Message == "已生成建议", "Invalidation hides advice but retains history.");
		panel.SetCurrentAdvice("新建议");
		panel.ClearCommand.Execute(null);
		Check(!panel.HasCurrentAdvice && panel.Entries.Count == 0, "Clear removes both areas.");
	}
}
