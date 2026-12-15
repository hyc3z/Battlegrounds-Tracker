using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using BoardCard = HearthMirror.Objects.BoardCard;

namespace Hearthstone_Deck_Tracker.Automation;

internal static class DecisionShopCapture
{
	internal static DecisionShopSnapshot Capture(GameV2 game, bool shopChoiceVisible)
	{
		if(game.IsBattlegroundsCombatPhase)
			return DecisionShopSnapshot.Closed;

		var special = Watchers.SpecialShopChoicesStateWatcher.CurrentState;
		var player = game.PlayerEntity;
		if(special?.IsActive == true)
			return CaptureTimewarp(special.BoardCards, game.Entities, player);

		// The log and the mirror can switch shops on different frames.
		if(shopChoiceVisible || player?.HasTag(GameTag.BACON_ALT_TAVERN_IN_PROGRESS) == true)
			return new DecisionShopSnapshot(DecisionShopKind.Timewarp, Array.Empty<DecisionCard>(), GetTimewarpTokens(player));

		return CaptureRegular(game.Opponent.Board);
	}

	internal static DecisionShopSnapshot CaptureRegular(IEnumerable<Entity> board)
	{
		var cards = new List<DecisionCard>();
		var nextSlot = 0;
		foreach(var entity in board.Where(e => e.IsInPlay && e.TakesBoardSlot)
			.OrderBy(e => e.ZonePosition > 0 ? e.ZonePosition : int.MaxValue))
		{
			// A pending entity may already have been filtered out by Player.PlayerEntities.
			var slot = Math.Max(nextSlot, entity.ZonePosition - 1);
			if(!string.IsNullOrEmpty(entity.Info.LatestCardId))
				cards.Add(DecisionSnapshotCapture.CaptureCard(entity, slot, GetPrice(entity)));
			nextSlot = slot + 1;
		}
		return new DecisionShopSnapshot(DecisionShopKind.Regular, cards.AsReadOnly());
	}

	internal static DecisionShopSnapshot CaptureTimewarp(IReadOnlyList<BoardCard> boardCards,
		IReadOnlyDictionary<int, Entity> entities, Entity? player)
	{
		var cards = new List<DecisionCard>(boardCards.Count);
		for(var slot = 0; slot < boardCards.Count; slot++)
		{
			var card = boardCards[slot];
			if(card == null || string.IsNullOrEmpty(card.CardId))
				continue;

			int? entityId = card.EntityId;
			if(entityId <= 0)
				entityId = null;

			// A stale entity or a different copy of the same card must not supply its price.
			if(entityId is int id && entities.TryGetValue(id, out var entity)
				&& !entity.Info.HasOutstandingTagChanges && entity.Info.LatestCardId == card.CardId)
			{
				var price = entity.HasTag(GameTag.BACON_TIMEWARPED) || entity.Tags.ContainsKey(GameTag.BACON_OVERRIDE_BG_COST)
					? GetPrice(entity) : null;
				cards.Add(DecisionSnapshotCapture.CaptureCard(entity, slot, price));
			}
			else
				cards.Add(DecisionSnapshotCapture.CaptureCard(card.CardId, entityId, slot));
		}
		return new DecisionShopSnapshot(DecisionShopKind.Timewarp, cards.AsReadOnly(), GetTimewarpTokens(player));
	}

	internal static int? GetTimewarpTokens(Entity? player)
	{
		if(player == null || !player.Tags.TryGetValue(GameTag.BACON_ALT_TAVERN_COIN, out var total)
			|| !player.Tags.TryGetValue(GameTag.BACON_ALT_TAVERN_COIN_USED, out var used)
			|| used < 0 || total < used)
			return null;
		return total - used;
	}

	internal static int? GetPrice(Entity entity)
	{
		if(entity.HasTag(GameTag.BACON_COSTS_HEALTH_TO_BUY) || entity.HasTag(GameTag.CARD_COSTS_HEALTH))
			return null;
		if(entity.Tags.TryGetValue(GameTag.BACON_OVERRIDE_BG_COST, out var price))
			return price >= 0 ? price : null;
		if(entity.HasTag(GameTag.BACON_REDUCE_BUY_COST))
			return null;
		return entity.Tags.TryGetValue(GameTag.COST, out price) && price >= 0 ? price : null;
	}
}
