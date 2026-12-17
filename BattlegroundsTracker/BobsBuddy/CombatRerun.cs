using System;
using System.Globalization;

namespace Hearthstone_Deck_Tracker.BobsBuddy
{
	internal static class CombatRerun
	{
		internal static bool CanRestore(bool verifiedReconnect, uint savedHandle, uint currentHandle, int combatTurn, int shoppingTurn)
			=> verifiedReconnect && savedHandle != 0 && savedHandle == currentHandle
				&& combatTurn > 0 && combatTurn == shoppingTurn - 1;

		internal static bool HasEnoughData(double winRate, int count, bool timedOut)
			=> winRate >= 0 && winRate <= 1 && count > 0 && (!timedOut || count > 500);

		// Compare the two percentages at the panel's precision, so identical displayed
		// chances never appear to differ due to simulation noise or binary rounding.
		private static decimal Percentage(double rate)
			=> Math.Round((decimal)rate * 100, 1, MidpointRounding.AwayFromZero);

		internal static (string Text, int Direction) Compare(double? original, double refreshed)
		{
			if(!(refreshed >= 0 && refreshed <= 1))
				return ("刷新失败，请重试", 0);
			if(original is not double rate || !(rate >= 0 && rate <= 1))
				return ("已刷新 · 上轮胜率不可用", 0);

			var baseline = Percentage(rate);
			var difference = Percentage(refreshed) - baseline;
			var label = "上轮 " + baseline.ToString("0.#", CultureInfo.InvariantCulture) + "% · 胜率";
			if(difference == 0)
				return (label + "持平", 0);
			var arrow = difference > 0 ? " ↑ " : " ↓ ";
			return (label + arrow + Math.Abs(difference).ToString("0.#", CultureInfo.InvariantCulture) + " 个百分点", Math.Sign(difference));
		}
	}
}
