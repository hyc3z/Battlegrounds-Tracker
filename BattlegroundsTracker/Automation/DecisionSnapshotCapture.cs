using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.BobsBuddy;
using Hearthstone_Deck_Tracker.Hearthstone;
using Entity = Hearthstone_Deck_Tracker.Hearthstone.Entities.Entity;

namespace Hearthstone_Deck_Tracker.Automation;

internal static class DecisionSnapshotCapture
{
	// Capture synchronously on the game event thread. Only the resulting values may cross an await.
	internal static DecisionSnapshot Capture(GameV2 game)
	{
		var player = game.Player;
		var resources = game.PlayerEntity;
		var gameId = game.CurrentGameStats?.GameId;
		var turn = game.GetTurnNumber();
		var combat = game.IsBattlegroundsCombatPhase;
		var entities = player.PlayerEntities.ToList();
		var board = entities.Where(e => e.IsInPlay).ToList();
		var hero = board.FirstOrDefault(e => e.IsHero);
		var upgrade = board.FirstOrDefault(e => e.CardId?.StartsWith("TB_BaconShopTechUp", StringComparison.Ordinal) == true);
		var hand = CaptureCards(BobsBuddyUtils.GetOrderedHandEntities(entities.Where(e => e.IsInHand)));
		var races = gameId.HasValue ? BattlegroundsUtils.GetAvailableRaces(gameId) : null;
		var anomaly = BattlegroundsUtils.GetBattlegroundsAnomalyDbfId(game.GameEntity);
		var shopChoice = !combat && Watchers.ChoicesWatcher.IsShopChoiceVisible;
		var shop = DecisionShopCapture.Capture(game, shopChoice);
		var offers = combat ? Array.Empty<int>() : player.OfferedEntityIds.ToArray();
		return new DecisionSnapshot
		{
			MatchId = gameId,
			HearthstoneBuild = game.MetaData.HearthstoneBuild,
			CapturedAtUtc = DateTime.UtcNow,
			Turn = turn,
			IsCombat = combat,
			ChoiceId = combat ? null : player.OfferedChoiceId,
			Hero = hero == null ? null : CaptureCard(hero, 0),
			Armor = hero?.GetTag(GameTag.ARMOR),
			Tier = ReadTag(hero, GameTag.PLAYER_TECH_LEVEL),
			TotalGold = ReadTag(resources, GameTag.RESOURCES),
			Gold = GetAvailableGold(resources),
			UpgradeCost = ReadTag(upgrade, GameTag.COST),
			FreeRefreshes = ReadTag(resources, GameTag.BACON_FREE_REFRESH_COUNT),
			ExtraGoldNextTurn = ReadTag(resources, GameTag.BACON_PLAYER_EXTRA_GOLD_NEXT_TURN),
			HandFreeSlots = player.MaxHandSize > 0 ? Math.Max(0, player.MaxHandSize - hand.Count) : null,
			Races = races == null ? Array.Empty<string>() : races.Where(r => r != Race.INVALID && r != Race.ALL)
				.Select(TranslateRace).Where(r => r.Length > 0).Distinct().ToList().AsReadOnly(),
			Anomaly = anomaly.HasValue ? FromDbfId(anomaly.Value) : null,
			Powers = board.Where(e => e.IsHeroPower).Select((e, i) =>
				new DecisionPower(CaptureCard(e, i, ReadTag(e, GameTag.COST)), BobsBuddyUtils.WasHeroPowerActivated(e, game.IsBattlegroundsDuosMatch)))
				.ToList().AsReadOnly(),
			Quests = entities.Where(e => e.IsInSecret && (e.IsQuest || e.IsSideQuest)).Select((e, i) =>
				new DecisionQuest(CaptureCard(e, i), e.GetTag(GameTag.QUEST_PROGRESS), e.GetTag(GameTag.QUEST_PROGRESS_TOTAL),
					FromDbfId(e.GetTag(GameTag.QUEST_REWARD_DATABASE_ID)))).ToList().AsReadOnly(),
			Rewards = CaptureCards(board.Where(e => e.IsBgsQuestReward)),
			Trinkets = CaptureCards(board.Where(e => e.IsBattlegroundsTrinket)),
			Board = CaptureCards(board.Where(e => e.IsMinion).OrderBy(e => e.GetTag(GameTag.ZONE_POSITION))),
			Hand = hand,
			Shop = shop,
			Offers = CaptureOffers(offers, game.Entities, shop, shopChoice),
			LastCombat = BobsBuddyInvoker.GetLastCombatSummary(gameId, combat ? turn : turn - 1),
			RecentActions = BattlegroundsActionHistory.GetRecent(15).AsReadOnly()
		};
	}

	internal static IReadOnlyList<DecisionCard> CaptureOffers(IReadOnlyList<int> ids,
		IReadOnlyDictionary<int, Entity> entities, DecisionShopSnapshot shop, bool shopChoiceVisible)
	{
		// Timewarp itself emits a choice. Only a distinct, nested choice should hide its prices.
		if(ids.Count == 0 || shopChoiceVisible || (shop.Kind == DecisionShopKind.Timewarp
			&& ids.All(id => shop.Cards.Any(card => card.EntityId == id))))
			return Array.Empty<DecisionCard>();
		return ids.Select((id, slot) => entities.TryGetValue(id, out var e) && !e.Info.HasOutstandingTagChanges
			? CaptureCard(e, slot) : new DecisionCard { EntityId = id, Slot = slot }).ToList().AsReadOnly();
	}

	internal static int? GetAvailableGold(Entity? player)
	{
		if(player == null || ReadTag(player, GameTag.RESOURCES) is not int total)
			return null;
		return Math.Max(0, total - player.GetTag(GameTag.RESOURCES_USED) + player.GetTag(GameTag.TEMP_RESOURCES));
	}

	private static int? ReadTag(Entity? entity, GameTag tag)
		=> entity != null && entity.Tags.TryGetValue(tag, out var value) && value >= 0 ? value : null;

	private static DecisionCard? FromDbfId(int dbfId)
		=> Database.GetCardFromDbfId(dbfId, false) is Card card ? CaptureCard(card.Id, null, 0) : null;

	internal static IReadOnlyList<DecisionCard> CaptureCards(IEnumerable<Entity> cards)
		=> cards.Select((e, slot) => CaptureCard(e, slot)).ToList().AsReadOnly();

	internal static DecisionCard CaptureCard(Entity entity, int slot, int? cost = null)
		=> CaptureCard(entity.Info.LatestCardId, entity.Id, slot, cost, entity);

	internal static DecisionCard CaptureCard(string? cardId, int? entityId, int slot, int? cost = null, Entity? entity = null)
	{
		var card = entity?.LatestCard ?? Database.GetCardFromId(cardId);
		var name = card?.LocalizedName;
		if(string.IsNullOrWhiteSpace(name))
			name = entity?.Name;
		var minion = entity?.IsMinion ?? (card?.TypeEnum == CardType.MINION);
		return new DecisionCard
		{
			CardId = cardId,
			EntityId = entityId,
			Slot = slot,
			Name = string.IsNullOrWhiteSpace(name) ? cardId ?? "未知" : name!,
			Text = CompactText(card?.Text, entity),
			IsMinion = minion,
			Attack = minion ? ReadTag(entity, GameTag.ATK) : null,
			Health = entity != null && entity.Tags.ContainsKey(GameTag.HEALTH) ? Math.Max(0, entity.Health) : null,
			Tier = ReadTag(entity, GameTag.TECH_LEVEL),
			Race = entity == null ? "" : TranslateRace((Race)entity.GetTag(GameTag.CARDRACE)),
			Cost = cost,
			CostsHealth = entity?.HasTag(GameTag.BACON_COSTS_HEALTH_TO_BUY) == true || entity?.HasTag(GameTag.CARD_COSTS_HEALTH) == true,
			Golden = entity?.HasTag(GameTag.PREMIUM) == true,
			Frozen = entity?.HasTag(GameTag.FROZEN) == true,
			Keywords = minion && entity != null ? Keywords(entity).ToList().AsReadOnly() : Array.Empty<string>()
		};
	}

	private static IEnumerable<string> Keywords(Entity e)
	{
		if(e.HasTag(GameTag.TAUNT)) yield return "嘲讽";
		if(e.HasTag(GameTag.DIVINE_SHIELD)) yield return "圣盾";
		if(e.HasTag(GameTag.POISONOUS)) yield return "剧毒";
		if(e.HasTag(GameTag.VENOMOUS)) yield return "烈毒";
		if(e.HasTag(GameTag.MEGA_WINDFURY)) yield return "超级风怒";
		else if(e.HasTag(GameTag.WINDFURY)) yield return "风怒";
		if(e.HasTag(GameTag.REBORN)) yield return "复生";
		if(e.HasTag(GameTag.STEALTH)) yield return "潜行";
		if(e.HasTag(GameTag.KEYWORD_RESILIENT)) yield return "坚韧";
	}

	private static string CompactText(string? text, Entity? entity)
	{
		if(string.IsNullOrWhiteSpace(text))
			return "";
		var cleaned = text!.Replace("\r", " ").Replace("\n", " ").Replace("  ", " ").Trim();
		if(entity != null && cleaned.Contains("{"))
		{
			if(entity.Tags.TryGetValue(GameTag.TAG_SCRIPT_DATA_NUM_1, out var first)) cleaned = cleaned.Replace("{0}", first.ToString());
			if(entity.Tags.TryGetValue(GameTag.TAG_SCRIPT_DATA_NUM_2, out var second)) cleaned = cleaned.Replace("{1}", second.ToString());
			if(entity.Tags.TryGetValue(GameTag.TAG_SCRIPT_DATA_NUM_3, out var third)) cleaned = cleaned.Replace("{2}", third.ToString());
		}
		return cleaned;
	}

	private static string TranslateRace(Race race) => race switch
	{
		Race.BEAST => "野兽",
		Race.DEMON => "恶魔",
		Race.DRAGON => "龙",
		Race.ELEMENTAL => "元素",
		Race.MECHANICAL => "机械",
		Race.MURLOC => "鱼人",
		Race.NAGA => "纳迦",
		Race.PIRATE => "海盗",
		Race.QUILBOAR => "野猪人",
		Race.UNDEAD => "亡灵",
		Race.ABERRATION => "畸变怪",
		Race.ALL => "全部种族",
		_ => ""
	};
}
