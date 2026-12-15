using System.Collections.Generic;
using System.Text;

namespace Hearthstone_Deck_Tracker.Automation;

// Keep rendering independent of Core.Game, the model request and the timing of replay writes.
internal static class BattlegroundsStateSerializer
{
	internal static string BuildPromptContext(DecisionSnapshot state)
	{
		var sb = new StringBuilder();
		var phase = state.IsCombat ? "战斗阶段" : state.Offers.Count > 0 ? "选择阶段"
			: state.Shop.Kind == DecisionShopKind.Timewarp ? "时空扭曲酒馆" : "购物阶段";
		sb.AppendLine("## 当前对局状态");
		sb.AppendLine($"- 回合：第 {state.Turn} 回合（{phase}）");
		sb.AppendLine($"- 英雄：{state.Hero?.Name ?? "未知"}（生命 {Value(state.Hero?.Health)} + 护甲 {Value(state.Armor)}）");
		sb.AppendLine($"- 酒馆等级：{Value(state.Tier)} 本（升本费用{Price(state.UpgradeCost, "铸币")}）");
		sb.AppendLine($"- 金币：当前可用 {Value(state.Gold)} / 本回合基础 {Value(state.TotalGold)}");
		if(state.FreeRefreshes.HasValue)
			sb.AppendLine($"- 免费刷新：{state.FreeRefreshes} 次");
		if(state.ExtraGoldNextTurn.HasValue)
			sb.AppendLine($"- 下回合额外铸币：{state.ExtraGoldNextTurn}（本回合不可用）");
		if(state.Races.Count > 0)
			sb.AppendLine($"- 本局可用种族：{string.Join("、", state.Races)}");
		if(state.Anomaly is { } anomaly)
			sb.AppendLine($"- 本局畸变：{anomaly.Name}（{anomaly.Text}）");
		foreach(var power in state.Powers)
			sb.AppendLine($"- 英雄技能：{power.Card.Name}（{Price(power.Card.Cost, "铸币")}，{(power.Exhausted ? "已用" : "未用")}）：{power.Card.Text}");
		foreach(var quest in state.Quests)
			sb.AppendLine($"- 进行中任务：{quest.Card.Name}（{quest.Progress}/{quest.Total}）→ 奖励：{quest.Reward?.Name ?? "未知"}（{quest.Reward?.Text}）");
		foreach(var reward in state.Rewards)
			sb.AppendLine($"- 任务奖励：{reward.Name}（{reward.Text}）");
		foreach(var trinket in state.Trinkets)
			sb.AppendLine($"- 饰品：{trinket.Name}（{trinket.Text}）");

		sb.AppendLine();
		sb.AppendLine($"## 我方场上阵容（从左到右共 {state.Board.Count} 个）");
		AppendCards(sb, state.Board, "空场");
		sb.AppendLine();
		var freeSlots = state.HandFreeSlots.HasValue ? $"，空位 {state.HandFreeSlots}" : "";
		sb.AppendLine($"## 我方手牌（共 {state.Hand.Count} 张{freeSlots}）");
		AppendCards(sb, state.Hand, "无手牌");
		if(!state.IsCombat && state.Offers.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("## 当前待选项（请先比较以下选项，完成选择后再评估商店）");
			AppendCards(sb, state.Offers, "选项加载中");
		}
		else if(!state.IsCombat && state.Shop.Kind != DecisionShopKind.Closed)
		{
			sb.AppendLine();
			var timewarp = state.Shop.Kind == DecisionShopKind.Timewarp;
			sb.AppendLine(timewarp
				? $"## 时空扭曲酒馆（剩余时光标记：{Value(state.Shop.TimewarpTokens)}，不可用普通铸币补足）"
				: $"## 当前酒馆商店（共 {state.Shop.Cards.Count} 个已识别项）");
			AppendCards(sb, state.Shop.Cards, timewarp ? "特殊商店加载中，暂不建议购买" : "暂无可确认的商品", timewarp ? "时光标记" : "铸币");
		}

		if(!string.IsNullOrWhiteSpace(state.LastCombat))
		{
			sb.AppendLine();
			sb.AppendLine(state.IsCombat ? "## 战斗参考" : "## 上一轮战斗参考");
			sb.AppendLine(state.LastCombat);
		}
		if(state.RecentActions.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("## 玩家近期操作记录");
			foreach(var act in state.RecentActions)
				sb.AppendLine($"- {act}");
		}
		return sb.ToString();
	}

	private static string Value(int? number) => number?.ToString() ?? "未知";
	private static string Price(int? cost, string currency) => cost.HasValue ? $"{cost} {currency}" : "未知";

	private static void AppendCards(StringBuilder sb, IReadOnlyList<DecisionCard> cards, string empty, string? currency = null)
	{
		if(cards.Count == 0)
			sb.AppendLine($"- （{empty}）");
		foreach(var card in cards)
		{
			var tags = new List<string>();
			if(card.Tier > 0) tags.Add($"{card.Tier}本");
			if(card.Race.Length > 0) tags.Add(card.Race);
			if(currency != null)
			{
				if(card.Frozen) tags.Add("已冻结");
				tags.Add(card.CostsHealth ? "消耗生命" : card.Cost.HasValue ? Price(card.Cost, currency) : "价格未知");
			}
			tags.AddRange(card.Keywords);
			sb.Append($"{card.Slot + 1}. {(card.IsMinion ? "[随从]" : "[卡牌]")} {(card.Golden ? "★金 " : "")}{card.Name}");
			if(card.IsMinion && (card.Attack.HasValue || card.Health.HasValue))
				sb.Append($" {Value(card.Attack)}/{Value(card.Health)}");
			if(tags.Count > 0)
				sb.Append($"（{string.Join("/", tags)}）");
			if(card.Text.Length > 0)
				sb.Append($" — {card.Text}");
			sb.AppendLine();
		}
	}
}
