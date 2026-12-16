using System;

namespace Hearthstone_Deck_Tracker.BobsBuddy;

internal static class BobsBuddyCompatibility
{
	// The remote minimum is an HDT release number, not the version of this fork or of the DLL.
	// From HearthSim/HDT-Releases v1.62.3: Bob's Buddy 1.111.26 and HearthDb 37.2.2.
	// Use four components so a minimum of 1.62.3.0 is equivalent to 1.62.3.
	internal static readonly Version UpstreamHdtVersion = new(1, 62, 3, 0);

	internal static bool RequiresUpdate(string? minimumVersion)
		=> Version.TryParse(minimumVersion, out var minimum) && minimum > UpstreamHdtVersion;
}
