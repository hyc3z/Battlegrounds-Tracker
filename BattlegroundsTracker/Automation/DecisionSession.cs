using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hearthstone_Deck_Tracker.Automation;

// Owned by the game/UI dispatcher. Detach a request before cancelling it, since cancellation
// callbacks can run synchronously. Its async caller owns disposal, even after a newer request starts.
internal sealed class DecisionRequest : IDisposable
{
	private readonly CancellationTokenSource _source = new();
	internal long Id { get; }
	internal DecisionSnapshot Snapshot { get; }
	internal CancellationToken Token => _source.Token;

	internal DecisionRequest(long id, DecisionSnapshot snapshot)
	{
		Id = id;
		Snapshot = snapshot;
	}

	internal void Cancel() => _source.Cancel();
	public void Dispose() => _source.Dispose();
}

internal sealed class DecisionSession
{
	private long _revision;
	private long _requestId;
	private (int Turn, bool Combat)? _phase;
	private uint _gameHandle;
	private DecisionRequest? _request;
	internal Guid MatchId { get; }
	internal Guid GameId { get; private set; }
	internal DecisionSnapshot? Current { get; private set; }
	internal bool AutomaticPending { get; private set; }
	internal bool IsRequesting => _request != null;
	internal bool HasAdvice { get; private set; }
	internal bool Watching => AutomaticPending || IsRequesting || HasAdvice;

	internal DecisionSession(Guid gameId, uint gameHandle)
	{
		GameId = MatchId = gameId;
		_gameHandle = gameHandle;
	}

	// GameStats can be recreated on reconnect. A non-zero, matching server game handle
	// allows us to retain the local match identity without persisting the handle.
	internal bool Reconnect(Guid gameId, uint gameHandle)
	{
		Invalidate();
		if(GameId != gameId && (_gameHandle == 0 || _gameHandle != gameHandle))
			return false;
		GameId = gameId;
		if(gameHandle != 0)
			_gameHandle = gameHandle;
		return true;
	}

	internal bool EnterPhase(int turn, bool combat, bool automatic = false)
	{
		if(_phase == (turn, combat))
			return false;
		Invalidate();
		_phase = (turn, combat);
		AutomaticPending = !combat && automatic;
		return true;
	}

	internal DecisionSnapshot Observe(DecisionSnapshot observed)
	{
		if(observed.MatchId != GameId)
			throw new InvalidOperationException("局面来自其他对局");
		if(Current != null)
		{
			if(SamePosition(Current, observed))
				return Current;
			if(!AutomaticPending || !IsInitialShopLoad(Current, observed))
				Stop();
		}
		return Current = observed with { MatchId = MatchId, Revision = ++_revision };
	}

	internal DecisionRequest BeginRequest()
	{
		if(Current == null || IsRequesting)
			throw new InvalidOperationException("当前局面无法开始新请求");
		AutomaticPending = HasAdvice = false;
		return _request = new DecisionRequest(++_requestId, Current);
	}

	internal bool Owns(DecisionRequest request) => _request == request && ReferenceEquals(Current, request.Snapshot);

	internal bool TryFinish(DecisionRequest request, bool success)
	{
		if(!Owns(request))
			return false;
		_request = null;
		HasAdvice = success;
		return true;
	}

	internal void Stop()
	{
		var previous = _request;
		_request = null;
		AutomaticPending = HasAdvice = false;
		previous?.Cancel();
	}

	internal void Invalidate()
	{
		Stop();
		Current = null;
	}

	// A shop can arrive in several log batches. Allow it to fill empty slots during
	// the startup delay, but never preserve an in-flight request or a visible tip.
	private static bool IsInitialShopLoad(DecisionSnapshot a, DecisionSnapshot b)
	{
		if(a.Turn != b.Turn || a.IsCombat || b.IsCombat || a.ChoiceId != b.ChoiceId
			|| a.Offers.Count != 0 || b.Offers.Count != 0 || a.Gold > b.Gold
			|| a.Shop.TimewarpTokens > b.Shop.TimewarpTokens || a.FreeRefreshes > b.FreeRefreshes)
			return false;
		if(a.Shop.Cards.Count == 0)
			return true;
		return a.Shop.Kind == b.Shop.Kind && a.Shop.Cards.Count < b.Shop.Cards.Count
			&& SamePosition(a with { Shop = b.Shop }, b)
			&& a.Shop.Cards.All(card => b.Shop.Cards.Any(other => SameCard(card, other)));
	}

	// Records compare their collection properties by reference. Compare ordered contents instead.
	// Log timestamps, the last simulation, localized names and UI hover are not decision changes.
	private static bool SamePosition(DecisionSnapshot a, DecisionSnapshot b)
		=> a.Turn == b.Turn && a.IsCombat == b.IsCombat && a.ChoiceId == b.ChoiceId
			&& a.Gold == b.Gold && a.TotalGold == b.TotalGold && a.FreeRefreshes == b.FreeRefreshes
			&& a.UpgradeCost == b.UpgradeCost && a.ExtraGoldNextTurn == b.ExtraGoldNextTurn
			&& a.Tier == b.Tier && a.Armor == b.Armor && a.HandFreeSlots == b.HandFreeSlots
			&& a.Shop.Kind == b.Shop.Kind && a.Shop.TimewarpTokens == b.Shop.TimewarpTokens
			&& SameList(a.Shop.Cards, b.Shop.Cards, SameCard) && SameList(a.Offers, b.Offers, SameCard)
			&& SameList(a.Hand, b.Hand, SameCard) && SameList(a.Board, b.Board, SameCard)
			&& SameCard(a.Hero, b.Hero) && SameCard(a.Anomaly, b.Anomaly)
			&& a.Races.SequenceEqual(b.Races)
			&& SameList(a.Powers, b.Powers, (x, y) => x.Exhausted == y.Exhausted && SameCard(x.Card, y.Card))
			&& SameList(a.Quests, b.Quests, (x, y) => x.Progress == y.Progress && x.Total == y.Total
				&& SameCard(x.Card, y.Card) && SameCard(x.Reward, y.Reward))
			&& SameList(a.Trinkets, b.Trinkets, SameCard) && SameList(a.Rewards, b.Rewards, SameCard);

	private static bool SameCard(DecisionCard? a, DecisionCard? b)
		=> ReferenceEquals(a, b) || (a != null && b != null
			&& a.EntityId == b.EntityId && a.CardId == b.CardId && a.Slot == b.Slot
			&& a.Cost == b.Cost && a.CostsHealth == b.CostsHealth && a.Frozen == b.Frozen
			&& a.Attack == b.Attack && a.Health == b.Health && a.Golden == b.Golden
			&& a.IsMinion == b.IsMinion && a.Tier == b.Tier && a.Race == b.Race
			&& a.Text == b.Text && a.Keywords.SequenceEqual(b.Keywords));

	private static bool SameList<T>(IReadOnlyList<T> a, IReadOnlyList<T> b, Func<T, T, bool> same)
	{
		if(a.Count != b.Count)
			return false;
		for(var i = 0; i < a.Count; i++)
			if(!same(a[i], b[i]))
				return false;
		return true;
	}
}
