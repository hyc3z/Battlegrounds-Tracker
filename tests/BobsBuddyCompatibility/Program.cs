using System;
using System.Reflection;
using BobsBuddy.Simulation;
using Hearthstone_Deck_Tracker.BobsBuddy;

var current = BobsBuddyCompatibility.UpstreamHdtVersion;
// Keep the declared HDT compatibility level tied to the actual release payload.
if(current != new Version(1, 62, 3, 0)
	|| typeof(Simulator).Assembly.GetName().Version != new Version(1, 111, 26, 0)
	|| Assembly.Load("BobsBuddy.Common").GetName().Version != new Version(1, 111, 26, 0)
	|| typeof(HearthDb.Card).Assembly.GetName().Version != new Version(37, 2, 2, 0))
	throw new InvalidOperationException("Check the bundled simulator and card data against the official HDT release.");

CheckMinimum(null, false);
CheckMinimum("invalid", false);
CheckMinimum("1.62.0", false);
CheckMinimum(current.ToString(3), false);
CheckMinimum(current.ToString(4), false);
CheckMinimum(new Version(current.Major, current.Minor, current.Build, current.Revision + 1).ToString(), true);
CheckMinimum(new Version(current.Major, current.Minor, current.Build + 1).ToString(), true);

// One vanilla Tabbycat per side. Neither attack order nor random targeting affects the result.
await CheckCombat(8, 1);
await CheckCombat(1, 1);
await CheckCombat(1, 8);
Console.WriteLine($"Bob's Buddy {typeof(Simulator).Assembly.GetName().Version}: version and combat checks passed.");

static void CheckMinimum(string? minimum, bool expected)
{
	if(BobsBuddyCompatibility.RequiresUpdate(minimum) != expected)
		throw new InvalidOperationException($"Wrong update status for minimum '{minimum}'.");
}

static async System.Threading.Tasks.Task CheckCombat(int friendlyStats, int enemyStats)
{
	var simulator = new Simulator();
	var input = new Input();
	input.SetTurn(1);
	AddTabbycat(input.Player, true, friendlyStats);
	AddTabbycat(input.Opponent, false, enemyStats);

	var result = await new SimulationRunner().SimulateMultiThreaded(input, 64, 1, 2000);
	var expectedRate = friendlyStats > enemyStats ? result.winRate
		: friendlyStats == enemyStats ? result.tieRate : result.lossRate;
	if(result.simulationCount <= 0 || expectedRate != 1)
		throw new InvalidOperationException($"Unexpected combat result for {friendlyStats} vs {enemyStats}.");

	void AddTabbycat(Player side, bool friendly, int stats)
	{
		side.Health = 30;
		side.Tier = 1;
		var cat = simulator.MinionFactory.CreateFromCardId(HearthDb.CardIds.NonCollectible.Neutral.Alleycat_TabbycatTokenBATTLEGROUNDS, friendly);
		cat.baseAttack = cat.maxAttack = stats;
		cat.baseHealth = cat.maxHealth = stats;
		cat.tier = 1;
		side.Side.Add(cat);
	}
}
