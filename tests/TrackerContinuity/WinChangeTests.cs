using System;
using Hearthstone_Deck_Tracker.BobsBuddy;

internal static class WinChangeTests
{
	internal static void Run()
	{
		static void Check(bool condition, string name)
		{
			if(!condition)
				throw new InvalidOperationException("Combat re-run: " + name);
		}

		const double baseline = 0.406;
		Check(CombatRerun.Compare(baseline, 0.531) == ("上轮 40.6% · 胜率 ↑ 12.5 个百分点", 1), "gain");
		Check(CombatRerun.Compare(baseline, 0.336) == ("上轮 40.6% · 胜率 ↓ 7 个百分点", -1), "same baseline after second refresh");
		Check(CombatRerun.Compare(0.5041, 0.5044) == ("上轮 50.4% · 胜率持平", 0), "unchanged at display precision");
		Check(CombatRerun.Compare(0, 1).Text.Contains("↑ 100 个百分点"), "zero is a known baseline");
		Check(CombatRerun.Compare(1, 0).Text.Contains("↓ 100 个百分点"), "maximum drop");
		Check(CombatRerun.Compare(null, 0.8) == ("已刷新 · 上轮胜率不可用", 0), "missing baseline");
		Check(CombatRerun.Compare(double.NaN, 0.8).Direction == 0, "invalid baseline");
		Check(!CombatRerun.HasEnoughData(double.NaN, 1000, false), "invalid re-run");
		Check(!CombatRerun.HasEnoughData(1, 0, false), "no trials");
		Check(!CombatRerun.HasEnoughData(0.5, 500, true), "short timeout");
		Check(CombatRerun.HasEnoughData(0.5, 501, true), "sufficient trials");
		Check(CombatRerun.HasEnoughData(1, 1, false), "deterministic result");

		Check(CombatRerun.CanRestore(true, 123, 123, 5, 6), "same game and previous combat");
		Check(!CombatRerun.CanRestore(false, 123, 123, 5, 6), "unverified player");
		Check(!CombatRerun.CanRestore(true, 0, 0, 5, 6), "unknown game");
		Check(!CombatRerun.CanRestore(true, 123, 456, 5, 6), "different game");
		Check(!CombatRerun.CanRestore(true, 123, 123, 5, 7), "missed combat");
		Check(!CombatRerun.CanRestore(true, 123, 123, 5, 0), "unknown shopping turn");
		Check(!CombatRerun.CanRestore(true, 123, 123, 0, 1), "no previous combat");
	}
}
