#region

using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using Hearthstone_Deck_Tracker.LogReader.Interfaces;
using Hearthstone_Deck_Tracker.Replay;

#endregion

namespace Hearthstone_Deck_Tracker.LogReader.Handlers
{
	internal class TagChangeHandler
	{
		private readonly TagChangeActions _tagChangeActions = new TagChangeActions();
		private readonly Queue<Tuple<int, Action>> _creationTagActionQueue = new Queue<Tuple<int, Action>>();

		public void TagChange(IHsGameState gameState, string rawTag, int id, string rawValue, IGame game, bool isCreationTag = false)
		{
			var tag = GameTagHelper.ParseEnum<GameTag>(rawTag);
			var value = GameTagHelper.ParseTag(tag, rawValue);
			TagChange(gameState, tag, id, value, game, isCreationTag);
		}

		public void TagChange(IHsGameState gameState, GameTag tag, int id, int value, IGame game, bool isCreationTag = false)
		{
			if(!game.Entities.ContainsKey(id))
				game.Entities.Add(id, new Entity(id));
			var entity = game.Entities[id];
			if(!UpdateTag(entity, tag, value, out var prevValue))
				return;

			if(isCreationTag)
			{
				var action = _tagChangeActions.FindAction(tag, game, gameState, id, value, prevValue);
				if(action != null)
				{
					entity.Info.HasOutstandingTagChanges = true;
					_creationTagActionQueue.Enqueue(new Tuple<int, Action>(id, action));
				}
			}
			else
				_tagChangeActions.FindAction(tag, game, gameState, id, value, prevValue)?.Invoke();
		}
		

		internal static bool UpdateTag(Entity entity, GameTag tag, int value, out int prevValue)
		{
			var known = entity.Tags.TryGetValue(tag, out prevValue);
			// Preserve explicitly logged free actions and empty balances without a spurious event.
			if(value != prevValue || (!known && tag is GameTag.COST or GameTag.BACON_OVERRIDE_BG_COST
				or GameTag.RESOURCES or GameTag.BACON_ALT_TAVERN_COIN or GameTag.BACON_ALT_TAVERN_COIN_USED
				or GameTag.BACON_FREE_REFRESH_COUNT or GameTag.BACON_PLAYER_EXTRA_GOLD_NEXT_TURN
				or GameTag.TAVERN_SPELL_ATTACK_INCREASE or GameTag.TAVERN_SPELL_HEALTH_INCREASE
				or GameTag.BACON_BLOODGEMBUFFATKVALUE or GameTag.BACON_BLOODGEMBUFFHEALTHVALUE
				or GameTag.BACON_ELEMENTAL_BUFFATKVALUE or GameTag.BACON_ELEMENTAL_BUFFHEALTHVALUE
				or GameTag.BACON_PIRATE_BUFFATKVALUE or GameTag.BACON_PIRATE_BUFFHEALTHVALUE
				or (GameTag)3148 or (GameTag)4468 or (GameTag)4469))
				entity.SetTag(tag, value);
			return value != prevValue;
		}

		public void InvokeQueuedActions(IGame game)
		{
			while(_creationTagActionQueue.Any())
			{
				var item = _creationTagActionQueue.Dequeue();
				item.Item2?.Invoke();
				Entity entity;
				if(_creationTagActionQueue.All(x => x.Item1 != item.Item1) && game.Entities.TryGetValue(item.Item1, out entity))
					entity.Info.HasOutstandingTagChanges = false;
			}
		}

		public void ClearQueuedActions() => _creationTagActionQueue.Clear();

	}
}
