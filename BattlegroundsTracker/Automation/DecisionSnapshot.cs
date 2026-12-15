using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Hearthstone_Deck_Tracker.Automation;

[JsonConverter(typeof(StringEnumConverter))]
internal enum DecisionShopKind { Closed, Regular, Timewarp }

internal sealed record DecisionShopSnapshot(DecisionShopKind Kind, IReadOnlyList<DecisionCard> Cards, int? TimewarpTokens = null)
{
	public static DecisionShopSnapshot Closed { get; } = new(DecisionShopKind.Closed, Array.Empty<DecisionCard>());
}

// Slot is zero-based within the captured zone. An absent price is different from a confirmed zero.
internal sealed record DecisionCard
{
	public int? EntityId { get; init; }
	public string? CardId { get; init; }
	public int Slot { get; init; }
	public string Name { get; init; } = "未知";
	public string Text { get; init; } = "";
	public bool IsMinion { get; init; }
	public bool Golden { get; init; }
	public bool Frozen { get; init; }
	public bool CostsHealth { get; init; }
	public int? Cost { get; init; }
	public int? Attack { get; init; }
	public int? Health { get; init; }
	public int? Tier { get; init; }
	public string Race { get; init; } = "";
	public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();
}

internal sealed record DecisionPower(DecisionCard Card, bool Exhausted);
internal sealed record DecisionQuest(DecisionCard Card, int Progress, int Total, DecisionCard? Reward);

// This is a player-visible snapshot, not a save of the simulator. It must never retain live entities.
internal sealed record DecisionSnapshot
{
	public int SchemaVersion => 1;
	public Guid? MatchId { get; init; }
	public long Revision { get; init; }
	public int? HearthstoneBuild { get; init; }
	public DateTime CapturedAtUtc { get; init; }
	public int Turn { get; init; }
	public bool IsCombat { get; init; }
	public int? ChoiceId { get; init; }
	public DecisionCard? Hero { get; init; }
	public int? Armor { get; init; }
	public int? Tier { get; init; }
	public int? Gold { get; init; }
	public int? TotalGold { get; init; }
	public int? UpgradeCost { get; init; }
	public int? FreeRefreshes { get; init; }
	public int? ExtraGoldNextTurn { get; init; }
	public int? HandFreeSlots { get; init; }
	public IReadOnlyList<string> Races { get; init; } = Array.Empty<string>();
	public DecisionCard? Anomaly { get; init; }
	public IReadOnlyList<DecisionPower> Powers { get; init; } = Array.Empty<DecisionPower>();
	public IReadOnlyList<DecisionQuest> Quests { get; init; } = Array.Empty<DecisionQuest>();
	public IReadOnlyList<DecisionCard> Rewards { get; init; } = Array.Empty<DecisionCard>();
	public IReadOnlyList<DecisionCard> Trinkets { get; init; } = Array.Empty<DecisionCard>();
	public IReadOnlyList<DecisionCard> Board { get; init; } = Array.Empty<DecisionCard>();
	public IReadOnlyList<DecisionCard> Hand { get; init; } = Array.Empty<DecisionCard>();
	public IReadOnlyList<DecisionCard> Offers { get; init; } = Array.Empty<DecisionCard>();
	public DecisionShopSnapshot Shop { get; init; } = DecisionShopSnapshot.Closed;
	public string? LastCombat { get; init; }
	public IReadOnlyList<string> RecentActions { get; init; } = Array.Empty<string>();
}
