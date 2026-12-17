using System;
using System.Linq;
using Hearthstone_Deck_Tracker.Hearthstone;

internal static class Program
{
	private static void Main()
	{
		WinChangeTests.Run();
		CheckRejoin();
		CheckBuffs();
		Console.WriteLine("Combat comparisons, verified reconnects and global bonus checks passed.");
	}

	private static void Check(bool condition, string name)
	{
		if(!condition)
			throw new InvalidOperationException(name);
	}

	private static void CheckRejoin()
	{
		var history = new BattlegroundsReconnect<object>();
		var snapshot = new object();
		var now = new DateTime(2026, 12, 17, 6, 0, 0, DateTimeKind.Utc);
		var account = (1UL, 2UL);
		void Save() => history.Save(111, 2, 6, account, now, snapshot);
		Save();
		history.Save(0, -1, 0, null, now, new object());
		Check(history.Take(false, 111, 2, 6, account, now) == null, "Wait for an explicit rejoin.");
		Check(history.Take(true, 0, 2, 6, account, now) == null, "Wait for a nonzero handle.");
		Check(history.Take(true, 111, -1, 6, account, now) == null, "Wait for the local player.");
		Check(history.Take(true, 111, 2, 0, account, now) == null, "Wait for the turn.");
		Check(history.Take(true, 111, 2, 6, null, now) == null, "Wait for the account.");
		Check(history.Take(true, 111, 2, 7, account, now.AddMinutes(1)) == snapshot, "Rejoin can advance a turn.");
		Check(!history.HasSnapshot, "Do not apply a snapshot twice.");
		Save();
		Check(history.Take(true, 112, 2, 6, account, now) == null && !history.HasSnapshot, "Reject another game.");
		Save();
		Check(history.Take(true, 111, 3, 6, account, now) == null, "Reject another player.");
		Save();
		Check(history.Take(true, 111, 2, 6, (1UL, 3UL), now) == null, "Reject another account.");
		Save();
		Check(history.Take(true, 111, 2, 5, account, now) == null, "Reject a turn rollback.");
		Save();
		Check(history.Take(true, 111, 2, 6, account, now.AddMinutes(16)) == null, "Expire old history.");
		Save();
		history.Clear();
		Check(history.Take(true, 111, 2, 6, account, now) == null, "End of game invalidates recovery.");
	}

	private static void CheckBuffs()
	{
		var old = new BattlegroundsBuffHistory<string>();
		old.Observe("blood_gem", "+12/+9");
		old.Observe("shop_dragon", "+7/+2");
		old.Observe("undead_bonus", "+9/+0");
		foreach(var key in new[] { "extra_gold", "free_refresh", "haunted_carapace", "mech_bonus", "unknown" })
			old.Observe(key, "expired");
		var current = new BattlegroundsBuffHistory<string>();
		current.Observe("blood_gem", "+8/+8");
		current.Restore(old);
		Check(current.Missing.OrderBy(x => x).SequenceEqual(new[] { "+7/+2", "+9/+0" }), "Live rows win, temporary rows stay gone.");
		current.Observe("shop_dragon", "+4/+1");
		current.Remove("undead_bonus");
		Check(!current.Missing.Any(), "Replace estimates, including a confirmed zero.");
		var next = new BattlegroundsBuffHistory<string>();
		next.Restore(current);
		Check(next.Missing.OrderBy(x => x).SequenceEqual(new[] { "+4/+1", "+8/+8" }), "Second disconnect uses the latest stats.");
	}
}
