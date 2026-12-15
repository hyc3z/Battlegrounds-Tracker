using System;
using System.Collections.Generic;
using HearthMirror.Objects;

namespace HearthWatcher.EventArgs;

public class SpecialShopChoicesArgs : System.EventArgs
{
	public bool IsActive { get; }
	public List<BoardCard> BoardCards { get; }
	public int MousedOverSlot { get; }

	public SpecialShopChoicesArgs(bool isActive, List<BoardCard> boardCards, int mousedOverSlot)
	{
		IsActive = isActive;
		BoardCards = boardCards ?? new List<BoardCard>();
		MousedOverSlot = mousedOverSlot;
	}

	public bool HasSameOffers(SpecialShopChoicesArgs? other)
	{
		if(other == null || IsActive != other.IsActive || BoardCards.Count != other.BoardCards.Count)
			return false;

		for(var i = 0; i < BoardCards.Count; i++)
		{
			var thisCard = BoardCards[i];
			var otherCard = other.BoardCards[i];
			if(thisCard?.EntityId != otherCard?.EntityId || thisCard?.CardId != otherCard?.CardId)
				return false;
		}
		return true;
	}

	public override bool Equals(object? obj)
	{
		if(obj is not SpecialShopChoicesArgs other || MousedOverSlot != other.MousedOverSlot || !HasSameOffers(other))
			return false;

		for(var i = 0; i < BoardCards.Count; i++)
		{
			if((BoardCards[i]?.Hovered ?? false) != (other.BoardCards[i]?.Hovered ?? false))
				return false;
		}

		return true;
	}

	public override int GetHashCode()
	{
		var hash = MousedOverSlot.GetHashCode();
		hash ^= IsActive.GetHashCode();
		foreach (var card in BoardCards)
		{
			hash ^= card?.EntityId?.GetHashCode() ?? 0;
			hash ^= card?.CardId?.GetHashCode() ?? 0;
			hash ^= (card?.Hovered ?? false).GetHashCode();
		}
		return hash;
	}
}
