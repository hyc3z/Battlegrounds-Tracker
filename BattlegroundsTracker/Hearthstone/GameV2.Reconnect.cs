using System;
using System.Threading.Tasks;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.BobsBuddy;
using Hearthstone_Deck_Tracker.Controls.Overlay.Battlegrounds.Session;
using Hearthstone_Deck_Tracker.Utility.Logging;

namespace Hearthstone_Deck_Tracker.Hearthstone;

public partial class GameV2
{
	private sealed class MatchHistory
	{
		internal readonly BattlegroundsBoardState Boards;
		internal readonly BattlegroundsDeityState Deities;
		internal readonly BattlegroundsBuffHistory<BattlegroundsGlobalStatsViewModel.BuffSnapshot> Bonuses;

		internal MatchHistory(GameV2 game)
		{
			Boards = game._battlegroundsBoardState;
			Deities = game._battlegroundsDeityState;
			Bonuses = game.BattlegroundsGlobalStatsViewModel.History;
		}
	}

	private readonly BattlegroundsReconnect<MatchHistory> _disconnectedMatch = new();
	private Guid? _connection;
	private bool _joinedInProgress;
	internal bool IsVerifiedBattlegroundsReconnect { get; private set; }
	private (ulong, ulong)? MatchAccount => MetaData.AccountId is { } account ? (account.Hi, account.Lo) : null;

	// Called only after HandleGameStart has replaced the previous connection's metadata.
	internal async Task BeginMatchConnection()
	{
		if(CurrentGameStats == null)
			return;
		var id = CurrentGameStats.GameId;
		_connection = id;
		// When Hearthstone relaunches, the first read can precede server information.
		// Retry here, never on the tag-change hot path or after a different game starts.
		for(var i = 0; i < 10 && (!(MetaData.ServerInfo?.GameHandle > 0) || MetaData.AccountId == null); i++)
		{
			await Task.Delay(500);
			if(_connection != id || CurrentGameStats?.GameId != id || IsInMenu)
				return;
			if(!(MetaData.ServerInfo?.GameHandle > 0))
				MetaData.ServerInfo = HearthMirror.Reflection.Client.GetServerInfo();
			MetaData.AccountId ??= HearthMirror.Reflection.Client.GetAccountId();
			if(IsBattlegroundsMatch)
				BattlegroundsGlobalStatsViewModel.ScheduleUpdate();
		}
	}

	internal void DetachBattlegroundsHistory(bool reconnectInPlace = false)
	{
		// Exiting the client and starting a new log both reset GameV2. The second,
		// empty reset must not overwrite the last playable state.
		if(!_disconnectedMatch.HasSnapshot && _connection.HasValue && _connection == CurrentGameStats?.GameId && IsBattlegroundsMatch
			&& !Spectator && GameEntity?.GetTag(GameTag.STATE) != (int)State.COMPLETE)
		{
			_disconnectedMatch.Save(MetaData.ServerInfo?.GameHandle ?? 0, Player.Id, GetTurnNumber(),
				MatchAccount, DateTime.UtcNow, new MatchHistory(this));
		}
		if(!reconnectInPlace)
			_connection = null;
		_joinedInProgress = IsVerifiedBattlegroundsReconnect = false;
		_battlegroundsGlobalStatsViewModel?.StartConnection();
	}

	internal void OnBattlegroundsJoin(bool inProgress)
	{
		_joinedInProgress = inProgress;
		if(!inProgress)
		{
			ForgetBattlegroundsHistory();
			return;
		}
		BattlegroundsGlobalStatsViewModel.ScheduleUpdate();
	}

	internal void ForgetBattlegroundsHistory(bool completed = false)
	{
		if(completed)
			_connection = null;
		_joinedInProgress = false;
		_disconnectedMatch.Clear();
		IsVerifiedBattlegroundsReconnect = false;
		BobsBuddyInvoker.ForgetLastCombat();
	}

	internal void TryRestoreBattlegroundsHistory()
	{
		if(IsVerifiedBattlegroundsReconnect)
		{
			BobsBuddyInvoker.TryRestoreLastCombat();
			return;
		}
		if(!_disconnectedMatch.HasSnapshot || !_joinedInProgress || !_connection.HasValue
			|| _connection != CurrentGameStats?.GameId || IsInMenu || Spectator || PlayerEntity == null
			|| GameEntity?.GetTag(GameTag.STATE) == (int)State.COMPLETE)
			return;
		var previous = _disconnectedMatch.Take(_joinedInProgress, MetaData.ServerInfo?.GameHandle ?? 0,
			Player.Id, GetTurnNumber(), MatchAccount, DateTime.UtcNow);
		if(previous == null)
			return;
		IsVerifiedBattlegroundsReconnect = true;
		_battlegroundsBoardState.RestoreMissing(previous.Boards);
		_battlegroundsDeityState.RestoreMissing(previous.Deities);
		BattlegroundsGlobalStatsViewModel.History.Restore(previous.Bonuses);
		BobsBuddyInvoker.TryRestoreLastCombat();
		Log.Info("Restored Battlegrounds history after a verified reconnect.");
	}
}
