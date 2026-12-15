using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using BoardCard = HearthMirror.Objects.BoardCard;
using Hearthstone_Deck_Tracker.Automation;
using Hearthstone_Deck_Tracker.LogReader.Handlers;
using Newtonsoft.Json;
using Entity = Hearthstone_Deck_Tracker.Hearthstone.Entities.Entity;
using static Hearthstone_Deck_Tracker.Automation.BattlegroundsStateSerializer;

internal static partial class Program
{
	[STAThread]
	private static void Main()
	{
		CheckResources();
		CheckRegularShop();
		CheckTimewarp();
		CheckSummary();
		CheckRevisions();
		CheckDelayedReplies();
		CheckTurnTransitions();
		CheckReconnect();
		CheckAdvicePanel();
		Console.WriteLine("Decision snapshot and session checks passed.");
	}

	private static void Check(bool condition, string description)
	{
		if(!condition)
			throw new InvalidOperationException(description);
	}

	private static Entity Minion(int id, int position)
	{
		var e = new Entity(id) { CardId = "DEMO_A", Name = "测试随从" };
		e.SetTag(GameTag.CARDTYPE, (int)CardType.MINION);
		e.SetTag(GameTag.ZONE, (int)Zone.PLAY);
		e.SetTag(GameTag.ZONE_POSITION, position);
		return e;
	}

	private static void CheckResources()
	{
		var player = new Entity(1);
		Check(DecisionSnapshotCapture.GetAvailableGold(player) == null, "Missing gold is unknown.");
		player.SetTag(GameTag.RESOURCES, 8);
		player.SetTag(GameTag.RESOURCES_USED, 3);
		player.SetTag(GameTag.TEMP_RESOURCES, 1);
		player.SetTag(GameTag.BACON_PLAYER_EXTRA_GOLD_NEXT_TURN, 4);
		Check(DecisionSnapshotCapture.GetAvailableGold(player) == 6, "Next-turn gold must not count.");
		player.SetTag(GameTag.BACON_ALT_TAVERN_COIN, 2);
		Check(DecisionShopCapture.GetTimewarpTokens(player) == null, "Unknown token spend.");
		player.SetTag(GameTag.BACON_ALT_TAVERN_COIN_USED, 2);
		Check(DecisionShopCapture.GetTimewarpTokens(player) == 0, "All tokens spent.");
		player.SetTag(GameTag.BACON_ALT_TAVERN_COIN_USED, 3);
		Check(DecisionShopCapture.GetTimewarpTokens(player) == null, "Inconsistent token balance.");
	}

	private static void CheckRegularShop()
	{
		var left = Minion(101, 1);
		Check(DecisionShopCapture.GetPrice(left) == null, "A missing price is unknown.");
		Check(!TagChangeHandler.UpdateTag(left, GameTag.COST, 0, out _), "Observing an initial zero must not dispatch a change.");
		Check(DecisionShopCapture.GetPrice(left) == 0, "An explicit zero cost is free.");
		Check(TagChangeHandler.UpdateTag(left, GameTag.COST, 3, out var beforePrice) && beforePrice == 0, "Normal tag changes must still dispatch.");
		Check(!TagChangeHandler.UpdateTag(left, GameTag.BACON_OVERRIDE_BG_COST, 0, out _), "A zero override is an observation, not a change.");
		left.SetTag(GameTag.TAUNT, 1);
		var loading = Minion(102, 2);
		loading.ClearCardId();
		var right = Minion(103, 3);
		var shop = DecisionShopCapture.CaptureRegular(new[] { right, loading, left });
		Check(shop.Kind == DecisionShopKind.Regular && shop.Cards.Count == 2, "Two visible cards.");
		Check(shop.Cards[0] is { Slot: 0, EntityId: 101, Cost: 0 }, "A zero override is free.");
		Check(shop.Cards[1] is { Slot: 2, EntityId: 103, Cost: null }, "Missing shop entries must not move later cards.");
		Check(DecisionShopCapture.CaptureRegular(new[] { left, right }).Cards[1].Slot == 2, "An entity still being created may be absent entirely.");
		var captured = new DecisionSnapshot { Shop = shop, Hand = DecisionSnapshotCapture.CaptureCards(new[] { right }) };
		var before = BuildPromptContext(captured);
		Check(before.Contains("0 铸币") && before.Contains("价格未知"), "Keep free and unknown prices distinct.");
		left.SetTag(GameTag.TAUNT, 0);
		right.Info.LatestCardId = "DEMO_B";
		right.SetTag(GameTag.COST, 3);
		right.SetTag(GameTag.BACON_COSTS_HEALTH_TO_BUY, 1);
		Check(DecisionShopCapture.GetPrice(right) == null, "Health costs are not coin costs.");
		Check(captured.Hand.Single().CardId == "DEMO_A" && shop.Cards[0].Keywords.Contains("嘲讽")
			&& BuildPromptContext(captured) == before, "Captured cards must not change with live entities.");
	}

	private static void CheckTimewarp()
	{
		var card = Minion(101, 1);
		card.SetTag(GameTag.COST, 2);
		card.SetTag(GameTag.BACON_TIMEWARPED, 1);
		var entities = new Dictionary<int, Entity> { [101] = card };
		var loading = DecisionShopCapture.CaptureTimewarp(Array.Empty<BoardCard>(), entities, null);
		Check(loading.Kind == DecisionShopKind.Timewarp && loading.Cards.Count == 0, "Wait for the active special shop.");
		var mirror = new[] { new BoardCard("DEMO_A", 101, 1, false) };
		var shop = DecisionShopCapture.CaptureTimewarp(mirror, entities, null);
		Check(shop.Cards.Single().Cost == 2, "A matching timewarp entity supplies its price.");
		Check(DecisionSnapshotCapture.CaptureOffers(new[] { 101 }, entities, shop, false).Count == 0, "Timewarp products must not hide their own prices.");
		Check(DecisionSnapshotCapture.CaptureOffers(new[] { 101 }, entities, loading, true).Count == 0, "Do not treat a loading shop as a discovery.");
		Check(DecisionSnapshotCapture.CaptureOffers(new[] { 201 }, entities, shop, false).Single().EntityId == 201, "A nested choice takes priority.");
		card.Info.LatestCardId = "DEMO_B";
		var stale = DecisionShopCapture.CaptureTimewarp(mirror, entities, null);
		Check(stale.Cards.Single() is { CardId: "DEMO_A", Cost: null }, "Do not reuse stale timewarp prices.");
	}

	private static void CheckSummary()
	{
		var state = new DecisionSnapshot
		{
			Turn = 6, Tier = 3, Gold = 8, ChoiceId = 7,
			Shop = new DecisionShopSnapshot(DecisionShopKind.Timewarp, new[] { new DecisionCard { Name = "特殊商品", Cost = 1 } }, 2),
			Offers = new[] { new DecisionCard { Name = "选择项", EntityId = 789 } }
		};
		var prompt = BuildPromptContext(state);
		Check(prompt.Contains("选择项") && !prompt.Contains("特殊商品"), "Active choice must supersede the underlying shop.");
		var shopping = BuildPromptContext(state with { ChoiceId = null, Offers = Array.Empty<DecisionCard>() });
		Check(shopping.Contains("1 时光标记") && shopping.Contains("升本费用未知"), "Use the right currency and preserve unknown cost.");
		var free = BuildPromptContext(state with { UpgradeCost = 0 });
		Check(free.Contains("升本费用0 铸币") && !free.Contains("已满本"), "Free is not the maximum tavern tier.");
		var combat = BuildPromptContext(state with { IsCombat = true });
		Check(!combat.Contains("选择项") && !combat.Contains("特殊商品"), "Neither offers nor shop cards belong in combat.");
		var restored = JsonConvert.DeserializeObject<DecisionSnapshot>(JsonConvert.SerializeObject(state));
		Check(restored?.ChoiceId == 7 && BuildPromptContext(restored) == prompt, "Saved snapshot must reproduce the same prompt.");
	}
}
