using System;
using System.Collections.Generic;

namespace Hearthstone_Deck_Tracker.Hearthstone;

// A client restart changes GameStats.GameId. Only the server handle survives it.
// Keep one detached match in memory, never a Power log or a live entity collection.
internal sealed class BattlegroundsReconnect<T> where T : class
{
	private T? _saved;
	private uint _handle;
	private int _player;
	private int _turn;
	private (ulong Hi, ulong Lo)? _account;
	private DateTime _savedAt;

	internal bool HasSnapshot => _saved != null;

	internal void Save(uint handle, int player, int turn, (ulong, ulong)? account, DateTime now, T data)
	{
		if(handle == 0 || player <= 0 || turn <= 0)
			return;
		_handle = handle;
		_player = player;
		_turn = turn;
		_account = account;
		_savedAt = now;
		_saved = data;
	}

	// Missing fields may arrive in a later batch. A definite mismatch retires the old match.
	internal T? Take(bool rejoined, uint handle, int player, int turn, (ulong, ulong)? account, DateTime now)
	{
		if(_saved == null || !rejoined || handle == 0 || player <= 0 || turn <= 0
			|| (_account.HasValue && !account.HasValue))
			return null;
		var saved = _saved;
		_saved = null;
		return _handle == handle && _player == player && turn >= _turn
			&& (!_account.HasValue || _account == account)
			&& now >= _savedAt && now - _savedAt <= TimeSpan.FromMinutes(15)
				? saved : null;
	}

	internal void Clear() => _saved = null;
}

// Only recover persistent bonuses. Consumables and combat auras may have expired
// while disconnected. A live observation replaces its saved value, even if smaller.
internal sealed class BattlegroundsBuffHistory<T>
{
	private readonly Dictionary<string, T> _saved = new();
	private readonly Dictionary<string, T> _previous = new();

	internal static bool IsPersistent(string key) => key.StartsWith("shop_", StringComparison.Ordinal)
		|| key is "blood_gem" or "beetle" or "undead_bonus" or "elemental_extra"
			or "tavern_elemental" or "tavern_minion" or "whelp_bonus" or "volumizer"
			or "deity" or "eternal_knight" or "automaton" or "sanlayn_scribe"
			or "growing_ooze" or "deep_blues" or "baller" or "max_gold"
			or "tavern_spell" or "beast_bonus" or "pirate_bonus";

	internal void Observe(string key, T value)
	{
		if(IsPersistent(key))
			_saved[key] = value;
		_previous.Remove(key);
	}

	internal void Remove(string key)
	{
		_previous.Remove(key);
		_saved.Remove(key);
	}

	internal void Restore(BattlegroundsBuffHistory<T> history)
	{
		foreach(var pair in history._saved)
		{
			if(!_saved.ContainsKey(pair.Key))
				_previous[pair.Key] = _saved[pair.Key] = pair.Value;
		}
	}

	internal IEnumerable<T> Missing => _previous.Values;
}
