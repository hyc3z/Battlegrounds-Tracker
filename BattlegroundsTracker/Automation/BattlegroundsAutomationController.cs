using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.BobsBuddy;
using Hearthstone_Deck_Tracker.Controls.Overlay.Battlegrounds.Automation;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility;
using Hearthstone_Deck_Tracker.Utility.Logging;

namespace Hearthstone_Deck_Tracker.Automation
{
	/// <summary>
	/// Coordinates experimental v2 Battlegrounds automation rules, LLM coach, crash auto-restart,
	/// and match review recording. All actions are foreground-gated and cancelable via F8.
	/// </summary>
	internal static class BattlegroundsAutomationController
	{
		private static readonly object Sync = new();
		private static readonly TimeSpan ReconnectCrashWindow = TimeSpan.FromSeconds(30);
		private static readonly TimeSpan AutoRestartCooldown = TimeSpan.FromSeconds(20);

		private static CancellationTokenSource? _activeCts;
		private static DecisionSession? _decisions;
		private static CancellationTokenSource? _shoppingDelay;
		private static int _lastTurn2UpgradeAttemptedGameHash;
		private static DateTime _lastTurn2UpgradeAttemptedUtc = DateTime.MinValue;
		private static DateTime _lastReconnectTriggeredUtc = DateTime.MinValue;
		private static DateTime _lastAutoRestartUtc = DateTime.MinValue;
		private static bool _isBusy;
		private static bool _isRestartingHearthstone;

		private static AutomationLogViewModel? UiLog => Core.Overlay?.AutomationLogVM;

		internal static bool IsBusy
		{
			get
			{
				lock(Sync)
					return _isBusy;
			}
		}

		private static void EmitLog(string message, AutomationLogLevel level = AutomationLogLevel.Info)
		{
			if(level == AutomationLogLevel.Error)
				Log.Error($"[Automation] {message}");
			else if(level == AutomationLogLevel.Warning)
				Log.Warn($"[Automation] {message}");
			else
				Log.Info($"[Automation] {message}");

			UiLog?.AddLog(message, level);
			BattlegroundsMatchRecorder.AppendLogLine(message);
		}

		private static void SetStatus(string status, AutomationLogLevel level = AutomationLogLevel.Info, bool isBusy = false)
		{
			// A positioning or upgrade callback must not hide the Stop button for an active request.
			if(_decisions?.IsRequesting == true)
				UiLog?.SetStatus("AI 思考中...", AutomationLogLevel.Busy, true);
			else
				UiLog?.SetStatus(status, level, isBusy);
		}

		internal static void NotifyReconnectTriggered()
		{
			OnReconnect();
			lock(Sync)
				_lastReconnectTriggeredUtc = DateTime.UtcNow;
			EmitLog("已触发一键断线重连", AutomationLogLevel.Info);
		}

		internal static void OnHearthstoneExited(bool wasInBgsMatch)
		{
			ResetAdvice("炉石传说已退出");

			bool recentlyReconnected;
			bool shouldAutoRestart;
			lock(Sync)
			{
				recentlyReconnected = _lastReconnectTriggeredUtc != DateTime.MinValue
					&& DateTime.UtcNow - _lastReconnectTriggeredUtc <= ReconnectCrashWindow;
				var cooldownElapsed = _lastAutoRestartUtc == DateTime.MinValue
					|| DateTime.UtcNow - _lastAutoRestartUtc >= AutoRestartCooldown;
				shouldAutoRestart = Config.Instance.BgsAutoRestartOnCrash
					&& (wasInBgsMatch || recentlyReconnected)
					&& cooldownElapsed
					&& !_isRestartingHearthstone;
				if(shouldAutoRestart)
				{
					_isRestartingHearthstone = true;
					_lastAutoRestartUtc = DateTime.UtcNow;
				}
			}

			if(wasInBgsMatch || recentlyReconnected)
				BattlegroundsMatchRecorder.OnHearthstoneExitedMidMatch(shouldAutoRestart);

			if(shouldAutoRestart)
			{
				SetStatus("闪退重启中...", AutomationLogLevel.Warning, isBusy: true);
				EmitLog(recentlyReconnected
					? "检测到断线重连后炉石闪退，准备自动重启炉石传说..."
					: "检测到对局中炉石意外退出，准备自动重启炉石传说...", AutomationLogLevel.Warning);
				_ = AutoRestartHearthstoneAsync();
			}
		}

		private static async Task AutoRestartHearthstoneAsync()
		{
			try
			{
				// Wait for the crashing Hearthstone process to fully exit before asking Battle.net to relaunch.
				await Task.Delay(1500);
				for(var i = 0; i < 10; i++)
				{
					if(Process.GetProcessesByName("Hearthstone").Length == 0)
						break;
					await Task.Delay(500);
				}

				if(User32.GetHearthstoneWindow() != IntPtr.Zero)
				{
					EmitLog("炉石传说已在运行，取消自动重启", AutomationLogLevel.Info);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				EmitLog("正在通过战网自动启动炉石传说...", AutomationLogLevel.Busy);
				await HearthstoneRunner.StartHearthstone();
				EmitLog("已发送炉石启动指令，等待自动重连回对局...", AutomationLogLevel.Success);
				SetStatus("等待重连...", AutomationLogLevel.Busy, isBusy: false);
			}
			catch(Exception ex)
			{
				EmitLog($"自动重启炉石失败：{ex.Message}", AutomationLogLevel.Error);
				Log.Error(ex);
				SetStatus("重启失败", AutomationLogLevel.Error, isBusy: false);
			}
			finally
			{
				lock(Sync)
					_isRestartingHearthstone = false;
			}
		}

		internal static void DismissAdvice()
		{
			if(_decisions is { HasAdvice: true } session)
				session.Stop();
		}

		internal static void CancelActive(string reason)
		{
			if(_decisions?.Watching == true)
			{
				_decisions.Stop();
				if(!Config.Instance.BgsSaveMatchReviews)
					CancelShoppingDelay();
				UiLog?.SetCurrentAdvice(null);
				SetStatus("已中止", AutomationLogLevel.Warning);
			}
			CancelAction(reason);
		}

		private static void CancelAction(string reason)
		{
			CancellationTokenSource? toCancel;
			lock(Sync)
			{
				toCancel = _activeCts;
				_activeCts = null;
			}
			if(toCancel == null)
				return;
			EmitLog($"中止当前任务：{reason}", AutomationLogLevel.Warning);
			SetStatus("已中止", AutomationLogLevel.Warning);
			try { toCancel.Cancel(); }
			catch(ObjectDisposedException) { }
		}

		private static void CancelShoppingDelay()
		{
			var delay = _shoppingDelay;
			_shoppingDelay = null;
			delay?.Cancel();
		}

		internal static void OnShutdown()
		{
			CancelShoppingDelay();
			BattlegroundsMatchRecorder.CancelTurnCaptures();
			_decisions?.Invalidate();
			_decisions = null;
		}

		private static bool CanObserve(GameV2 game) => !Core.IsShuttingDown && !game.IsInMenu
			&& game.CurrentGameStats != null && game.IsBattlegroundsSoloMatch && !game.Spectator
			&& game.GameEntity?.GetTag(GameTag.STATE) != (int)State.COMPLETE;

		private static DecisionSession GetSession(GameV2 game)
		{
			var gameId = game.CurrentGameStats!.GameId;
			if(_decisions?.GameId == gameId)
				return _decisions;

			var handle = game.MetaData.ServerInfo?.GameHandle ?? 0;
			if(_decisions != null)
			{
				CancelShoppingDelay();
				UiLog?.SetCurrentAdvice(null);
				if(_decisions.Reconnect(gameId, handle))
					return _decisions;

				// A short crash interval alone does not prove that this is the same match.
				BattlegroundsMatchRecorder.CloseUnconfirmedMatch();
				BattlegroundsActionHistory.Reset();
			}
			return _decisions = new DecisionSession(gameId, handle);
		}

		internal static void OnGameStart(GameV2 game)
		{
			ResetAdvice("对局开始");
			if(CanObserve(game))
				GetSession(game);
		}

		internal static void OnReconnect()
		{
			ResetAdvice("正在重连");
			BattlegroundsMatchRecorder.CancelTurnCaptures();
		}

		private static void ResetAdvice(string reason)
		{
			CancelShoppingDelay();
			CancelActive(reason);
			_decisions?.Invalidate();
		}

		internal static void OnShoppingTurnStart(GameV2 game, int turn)
		{
			if(!CanObserve(game))
			{
				CancelActive("已离开单人战棋对局");
				return;
			}
			var session = GetSession(game);
			if(!session.EnterPhase(turn, combat: false, automatic: Config.Instance.BgsLlmAutoAdviseOnTurnStart))
				return;

			CancelShoppingDelay();
			CancelAction("进入新回合");
			UiLog?.SetCurrentAdvice(null);
			BattlegroundsMatchRecorder.OnShoppingTurnStart(game, turn);

			var tier = game.Player.Hero?.GetTag(GameTag.PLAYER_TECH_LEVEL) ?? 0;
			var gold = DecisionSnapshotCapture.GetAvailableGold(game.PlayerEntity);
			SetStatus($"购物中 (T{turn})");
			EmitLog($"第 {turn} 回合购物开始（{tier} 本，可用金币 {gold?.ToString() ?? "未知"}）");

			if(turn == 2)
			{
				if(Config.Instance.BgsAutoUpgradeTurn2)
					_ = TryAutoUpgradeTurn2Async(game);
				else
					EmitLog("T2 自动升本未开启（可在设置中启用）");
			}

			if(Config.Instance.BgsSaveMatchReviews || session.AutomaticPending)
				_ = CaptureShoppingStartAsync(game, session, turn);
		}

		internal static void OnCombatStart(GameV2 game, int turn, bool simulationEnabled)
		{
			if(!CanObserve(game))
			{
				CancelActive("战斗开始");
				return;
			}
			var session = GetSession(game);
			if(!session.EnterPhase(turn, combat: true))
				return;
			CancelShoppingDelay();
			CancelAction("战斗开始");
			UiLog?.SetCurrentAdvice(null);
			SetStatus("战斗中");
			if(Config.Instance.BgsSaveMatchReviews)
			{
				try
				{
					var combat = DecisionSnapshotCapture.Capture(game);
					var snapshot = session.Observe(combat with { Turn = turn, LastCombat = null });
					BattlegroundsMatchRecorder.OnCombatStart(game, snapshot, simulationEnabled);
				}
				catch(Exception ex)
				{
					Log.Warn($"[Automation] 战斗阶段快照采集失败：{ex.Message}");
				}
			}
		}

		internal static void OnGameEnd(GameV2 game)
		{
			CancelShoppingDelay();
			CancelActive("对局结束");
			_decisions = null;
			BattlegroundsMatchRecorder.OnGameEnd(game);
			BattlegroundsActionHistory.Reset();
			SetStatus("待机");
		}

		internal static async Task CaptureManualScreenshotAsync()
		{
			var ok = await BattlegroundsMatchRecorder.CaptureManualScreenshotAsync(Core.Game);
			if(ok)
				EmitLog("已保存复盘截图", AutomationLogLevel.Success);
			else
				EmitLog("截图跳过（需在酒馆战棋对局中且炉石窗口在前台）", AutomationLogLevel.Warning);
		}

		private static async Task CaptureShoppingStartAsync(GameV2 game, DecisionSession session, int turn)
		{
			using var delay = new CancellationTokenSource();
			_shoppingDelay = delay;
			try
			{
				// Record once even when the user stopped automatic advice or already asked manually.
				await Task.Delay(1500, delay.Token);
				if(_shoppingDelay != delay)
					return;
				_shoppingDelay = null;
				if(!IsLive(game, session) || game.IsBattlegroundsCombatPhase || game.GetTurnNumber() != turn)
				{
					if(session.AutomaticPending)
						session.Stop();
					return;
				}
				if(!session.AutomaticPending && !Config.Instance.BgsSaveMatchReviews)
					return;

				var snapshot = Observe(game, session);
				BattlegroundsMatchRecorder.RecordShoppingSnapshot(game, snapshot);
				if(session.AutomaticPending)
				{
					if(Config.Instance.BgsLlmAutoAdviseOnTurnStart)
						_ = AskAsync(session);
					else
						session.Stop();
				}
			}
			catch(OperationCanceledException) when(delay.IsCancellationRequested) { }
			catch(Exception ex)
			{
				if(session.AutomaticPending)
					session.Stop();
				Log.Warn($"[Automation] 购物阶段快照采集失败：{ex.Message}");
			}
			finally
			{
				if(_shoppingDelay == delay)
					_shoppingDelay = null;
			}
		}

		private static bool IsLive(GameV2 game, DecisionSession session)
			=> _decisions == session && CanObserve(game) && session.GameId == game.CurrentGameStats?.GameId;

		private static DecisionSnapshot Observe(GameV2 game, DecisionSession session)
		{
			var hadAdvice = session.IsRequesting || session.HasAdvice;
			var wasPending = session.AutomaticPending;
			var snapshot = session.Observe(DecisionSnapshotCapture.Capture(game));
			if(wasPending && !session.AutomaticPending && !Config.Instance.BgsSaveMatchReviews)
				CancelShoppingDelay();
			if(hadAdvice && !session.Watching)
				ClearStaleAdvice();
			return snapshot;
		}

		private static void ClearStaleAdvice()
		{
			UiLog?.SetCurrentAdvice(null);
			SetStatus("局面已变化，可重新提问", isBusy: IsBusy);
		}

		// One check per power-log batch or mirror event. Never submit a new model request here.
		internal static void OnDecisionStateChanged(GameV2 game)
		{
			var dispatcher = Application.Current?.Dispatcher;
			if(dispatcher != null && !dispatcher.CheckAccess())
			{
				dispatcher.InvokeAsync(() => OnDecisionStateChanged(game));
				return;
			}
			if(_decisions is not { Watching: true } session)
				return;
			try
			{
				if(IsLive(game, session))
				{
					Observe(game, session);
					return;
				}
			}
			catch(Exception ex)
			{
				Log.Warn($"[Automation] 无法核对当前局面：{ex.Message}");
			}
			session.Invalidate();
			ClearStaleAdvice();
		}

		internal static Task RequestLlmAdviceAsync()
		{
			var game = Core.Game;
			if(!CanObserve(game) || game.GetTurnNumber() < 1)
			{
				EmitLog("请在单人酒馆战棋对局开始后提问", AutomationLogLevel.Warning);
				return Task.CompletedTask;
			}
			try
			{
				var session = GetSession(game);
				Observe(game, session);
				if(!session.IsRequesting)
					return AskAsync(session);
				EmitLog("AI 正在分析中，请稍候...", AutomationLogLevel.Warning);
			}
			catch(Exception ex)
			{
				_decisions?.Invalidate();
				ClearStaleAdvice();
				Log.Warn($"[Automation] 无法读取当前局面：{ex.Message}");
				EmitLog("未能读取当前局面，请稍后重试", AutomationLogLevel.Warning);
			}
			return Task.CompletedTask;
		}

		private static async Task AskAsync(DecisionSession session)
		{
			using var request = session.BeginRequest();
			LlmAdviceResponse response;
			try
			{
				if(!Config.Instance.BgsSaveMatchReviews)
					CancelShoppingDelay();
				if(UiLog is { } ui)
				{
					ui.IsExpanded = true;
					ui.SetCurrentAdvice(null);
					ui.SetStatus("AI 思考中...", AutomationLogLevel.Busy, true);
				}
				EmitLog($"正在分析第 {request.Snapshot.Turn} 回合局面...", AutomationLogLevel.Busy);
				var prompt = BattlegroundsStateSerializer.BuildPromptContext(request.Snapshot);
				response = await LlmAdvisorClient.RequestAdviceAsync(prompt, request.Token);
			}
			catch(OperationCanceledException) when(request.Token.IsCancellationRequested)
			{
				return;
			}
			catch(OperationCanceledException)
			{
				response = new LlmAdviceResponse(false, "AI 请求超时，请稍后重试", 0);
			}
			catch(Exception)
			{
				response = new LlmAdviceResponse(false, "AI 分析异常，请稍后重试", 0);
			}

			var dispatcher = Application.Current?.Dispatcher;
			if(dispatcher != null && !dispatcher.CheckAccess())
				await dispatcher.InvokeAsync(() => PublishAdvice(session, request, response));
			else
				PublishAdvice(session, request, response);
		}

		private static void PublishAdvice(DecisionSession session, DecisionRequest request, LlmAdviceResponse response)
		{
			// Both success and failure must survive a fresh, synchronous check on the UI thread.
			if(_decisions != session || !session.Owns(request))
				return;
			OnDecisionStateChanged(Core.Game);
			if(!session.TryFinish(request, response.Success))
				return;

			if(response.Success)
			{
				UiLog?.SetCurrentAdvice(response.Content);
				BattlegroundsMatchRecorder.RecordAiAdvice(request.Snapshot, response.Content);
				EmitLog($"第 {request.Snapshot.Turn} 回合建议已生成（耗时 {response.ElapsedMs / 1000.0:0.1}s）", AutomationLogLevel.Advice);
				SetStatus("AI 建议就绪", AutomationLogLevel.Success, IsBusy);
			}
			else
			{
				UiLog?.AddLog(response.Content, AutomationLogLevel.Error);
				SetStatus("AI 调用失败", AutomationLogLevel.Error, IsBusy);
			}
		}

		private static async Task TryAutoUpgradeTurn2Async(GameV2 game)
		{
			var gameHash = game.CurrentGameStats?.GameId.GetHashCode() ?? 0;
			if((gameHash != 0 && gameHash == _lastTurn2UpgradeAttemptedGameHash)
				|| DateTime.UtcNow - _lastTurn2UpgradeAttemptedUtc < TimeSpan.FromMinutes(2))
				return;

			var ct = BeginTask();
			if(ct == null)
				return;

			try
			{
				SetStatus("T2 准备升本...", AutomationLogLevel.Busy, isBusy: true);
				EmitLog("T2 自动升本：等待过场动画 (1.2s)...", AutomationLogLevel.Busy);

				// Wait for the turn-start shopping transition animation to finish before clicking.
				await Task.Delay(1200, ct.Value);

				if(game.IsBattlegroundsCombatPhase || game.GetTurnNumber() != 2)
					return;

				var currentTier = game.Player.Hero?.GetTag(GameTag.PLAYER_TECH_LEVEL) ?? 0;
				if(currentTier != 1)
				{
					EmitLog($"T2 跳过升本：当前已是 {currentTier} 本", AutomationLogLevel.Warning);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				var upgradeButton = game.Player.Board.FirstOrDefault(e =>
					e.IsInPlay && (e.CardId?.StartsWith("TB_BaconShopTechUp", StringComparison.Ordinal) ?? false));
				if(upgradeButton == null)
				{
					EmitLog("T2 跳过升本：未检测到升本按钮实体", AutomationLogLevel.Warning);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				var upgradeCost = upgradeButton.GetTag(GameTag.COST);
				var availableGold = DecisionSnapshotCapture.GetAvailableGold(game.PlayerEntity) ?? 0;
				if(upgradeCost <= 0 || availableGold < upgradeCost)
				{
					EmitLog($"T2 跳过升本：金币不足 ({availableGold}/{upgradeCost})", AutomationLogLevel.Warning);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				if(!BattlegroundsBoardCoordinates.TryGetClientRect(out var clientRect))
				{
					EmitLog("T2 跳过升本：无法获取炉石窗口区域", AutomationLogLevel.Warning);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				_lastTurn2UpgradeAttemptedGameHash = gameHash;
				_lastTurn2UpgradeAttemptedUtc = DateTime.UtcNow;
				var target = BattlegroundsBoardCoordinates.GetTavernUpgradeButton(clientRect);
				SetStatus("T2 点击升本...", AutomationLogLevel.Busy, isBusy: true);
				EmitLog($"T2 点击升本按钮 ({target.X}, {target.Y})，费用 {upgradeCost} 金", AutomationLogLevel.Busy);
				await InputController.ClickAsync(target, ct.Value);

				await Task.Delay(500, ct.Value);
				var newTier = game.Player.Hero?.GetTag(GameTag.PLAYER_TECH_LEVEL) ?? 0;
				if(newTier >= 2)
				{
					EmitLog($"T2 自动升本成功：当前 {newTier} 本", AutomationLogLevel.Success);
					SetStatus($"已升至 {newTier} 本", AutomationLogLevel.Success, isBusy: false);
				}
				else
				{
					EmitLog($"T2 已点击升本，但当前仍为 {newTier} 本（可能坐标需微调）", AutomationLogLevel.Warning);
					SetStatus("升本未生效", AutomationLogLevel.Warning, isBusy: false);
				}
			}
			catch(OperationCanceledException ex)
			{
				EmitLog($"T2 自动升本已中止：{ex.Message}", AutomationLogLevel.Warning);
				SetStatus("已中止", AutomationLogLevel.Warning, isBusy: false);
			}
			catch(Exception ex)
			{
				EmitLog($"T2 自动升本异常：{ex.Message}", AutomationLogLevel.Error);
				Log.Error(ex);
				SetStatus("执行异常", AutomationLogLevel.Error, isBusy: false);
			}
			finally
			{
				EndTask();
			}
		}

		internal static async Task OptimizeAndApplyPositioningAsync()
		{
			if(!BobsBuddyInvoker.CanRerunLastCombat)
			{
				EmitLog("当前无法优化站位（需在购物阶段且有上轮对手记录）", AutomationLogLevel.Warning);
				return;
			}

			var ct = BeginTask();
			if(ct == null)
			{
				EmitLog("已有自动操作正在执行，请等待或按 F8 中止", AutomationLogLevel.Warning);
				return;
			}

			var display = Core.Overlay.BobsBuddyDisplay;
			try
			{
				var context = BobsBuddyInvoker.TryCreateRerunContext();
				if(context == null)
				{
					EmitLog("未能读取当前阵容或上轮对手数据", AutomationLogLevel.Warning);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				SetStatus("搜索最优站位...", AutomationLogLevel.Busy, isBusy: true);
				EmitLog($"开始搜索最优站位（我方 {context.PlayerEntityIds.Length} 怪 vs 第 {context.CombatTurn} 回合对手）...", AutomationLogLevel.Busy);

				display.SetErrorState(BobsBuddyErrorState.None, null, true);
				display.HidePercentagesShowSpinners();

				var result = await PositioningOptimizer.OptimizeAsync(context, ct.Value);
				if(result == null)
				{
					display.ShowPercentagesHideSpinners();
					EmitLog("站位模拟未返回结果", AutomationLogLevel.Warning);
					SetStatus("待机", AutomationLogLevel.Info, isBusy: false);
					return;
				}

				display.ShowCompletedSimulation(
					result.BestOutput.winRate,
					result.BestOutput.tieRate,
					result.BestOutput.lossRate,
					result.BestOutput.theirDeathRate,
					result.BestOutput.myDeathRate,
					result.BestOutput.damageResults.ToList());

				var baseWin = result.BaselineOutput.winRate * 100;
				var bestWin = result.BestOutput.winRate * 100;
				var baseTie = result.BaselineOutput.tieRate * 100;
				var bestTie = result.BestOutput.tieRate * 100;

				if(!result.ShouldReorder)
				{
					EmitLog($"当前站位已接近最优（胜 {baseWin:0.#}% / 平 {baseTie:0.#}%），无需调整", AutomationLogLevel.Success);
					SetStatus("站位已最优", AutomationLogLevel.Success, isBusy: false);
					return;
				}

				var recommendedNames = string.Join(" → ", result.BestEntityIds.Select(id => GetEntityDisplayName(Core.Game, id)));
				EmitLog($"找到更优站位：胜 {baseWin:0.#}% → {bestWin:0.#}%（平 {bestTie:0.#}%）", AutomationLogLevel.Success);
				EmitLog($"推荐顺序：{recommendedNames}");

				if(!Config.Instance.BgsAutoPositioningApply)
				{
					EmitLog("仅模拟模式（未开启自动拖拽），跳过操作", AutomationLogLevel.Info);
					SetStatus("测算完成", AutomationLogLevel.Success, isBusy: false);
					return;
				}

				await ApplyBoardOrderAsync(Core.Game, result.BestEntityIds, ct.Value);
				EmitLog("最优站位调整完成", AutomationLogLevel.Success);
				SetStatus($"已调优 ({bestWin:0.#}%胜)", AutomationLogLevel.Success, isBusy: false);
			}
			catch(OperationCanceledException ex)
			{
				EmitLog($"站位优化已中止：{ex.Message}", AutomationLogLevel.Warning);
				SetStatus("已中止", AutomationLogLevel.Warning, isBusy: false);
				display.ShowPercentagesHideSpinners();
			}
			catch(Exception ex)
			{
				EmitLog($"站位优化异常：{ex.Message}", AutomationLogLevel.Error);
				Log.Error(ex);
				SetStatus("执行异常", AutomationLogLevel.Error, isBusy: false);
				display.ShowPercentagesHideSpinners();
			}
			finally
			{
				EndTask();
			}
		}

		private static async Task ApplyBoardOrderAsync(GameV2 game, int[] targetEntityIds, CancellationToken ct)
		{
			var initialIds = GetLivePlayerBoardEntityIds(game);
			if(initialIds.Length != targetEntityIds.Length || !new HashSet<int>(initialIds).SetEquals(targetEntityIds))
			{
				EmitLog("搜索期间场面已变化，放弃自动拖拽", AutomationLogLevel.Warning);
				return;
			}

			var plannedMoves = PositioningOptimizer.PlanMinimalMoves(initialIds, targetEntityIds);
			EmitLog($"规划最少拖拽步骤：共 {plannedMoves.Count} 步", AutomationLogLevel.Busy);

			for(var step = 0; step < plannedMoves.Count; step++)
			{
				var move = plannedMoves[step];
				if(game.IsBattlegroundsCombatPhase)
					throw new OperationCanceledException("已进入战斗阶段，停止调整站位。");

				// Re-read live board order before every drag in case a previous drag shifted unexpectedly.
				var liveIds = GetLivePlayerBoardEntityIds(game);
				if(liveIds.Length != targetEntityIds.Length)
					throw new OperationCanceledException("场面随从数量发生变化，停止调整站位。");

				var liveFrom = Array.IndexOf(liveIds, move.EntityId);
				if(liveFrom < 0)
					throw new OperationCanceledException($"找不到随从实体 {move.EntityId}，停止调整站位。");
				if(liveFrom == move.TargetIndex)
					continue;

				if(!BattlegroundsBoardCoordinates.TryGetClientRect(out var clientRect))
					throw new OperationCanceledException("无法获取炉石窗口区域。");

				var fromPt = BattlegroundsBoardCoordinates.GetPlayerMinionSlot(clientRect, liveIds.Length, liveFrom);
				var toPt = BattlegroundsBoardCoordinates.GetPlayerMinionDropTarget(clientRect, liveIds.Length, move.TargetIndex);
				var name = GetEntityDisplayName(game, move.EntityId);

				SetStatus($"拖拽中 ({step + 1}/{plannedMoves.Count})...", AutomationLogLevel.Busy, isBusy: true);
				EmitLog($"拖拽 [{name}] 位置 {liveFrom + 1} → {move.TargetIndex + 1} ({fromPt.X},{fromPt.Y} → {toPt.X},{toPt.Y})", AutomationLogLevel.Busy);
				await InputController.DragAsync(fromPt, toPt, ct);

				// Wait briefly for Power.log ZONE_POSITION to reflect the drag before starting the next one.
				var settled = await WaitForEntityPositionAsync(game, move.EntityId, move.TargetIndex, timeoutMs: 800, ct);
				if(!settled)
					EmitLog($"[{name}] 未在 0.8s 内确认落位 {move.TargetIndex + 1}，继续下一步", AutomationLogLevel.Warning);
			}
		}

		private static string GetEntityDisplayName(GameV2 game, int entityId)
		{
			if(game.Entities.TryGetValue(entityId, out var entity))
			{
				var localized = entity.LatestCard.LocalizedName;
				if(!string.IsNullOrWhiteSpace(localized))
					return localized!;
				if(!string.IsNullOrWhiteSpace(entity.Name))
					return entity.Name!;
			}
			return $"#{entityId}";
		}

		private static async Task<bool> WaitForEntityPositionAsync(GameV2 game, int entityId, int expectedZeroBasedIndex, int timeoutMs, CancellationToken ct)
		{
			var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
			while(DateTime.UtcNow < deadline)
			{
				var liveIds = GetLivePlayerBoardEntityIds(game);
				if(Array.IndexOf(liveIds, entityId) == expectedZeroBasedIndex)
					return true;
				await Task.Delay(50, ct);
			}
			return false;
		}

		private static int[] GetLivePlayerBoardEntityIds(GameV2 game)
			=> BobsBuddyUtils.GetOrderedMinions(game.Player.Board)
				.Where(e => e.IsControlledBy(game.Player.Id))
				.Select(e => e.Id)
				.ToArray();

		private static CancellationToken? BeginTask()
		{
			lock(Sync)
			{
				if(_isBusy)
					return null;
				_isBusy = true;
				_activeCts?.Dispose();
				_activeCts = new CancellationTokenSource();
				return _activeCts.Token;
			}
		}

		private static void EndTask()
		{
			lock(Sync)
			{
				_isBusy = false;
				_activeCts?.Dispose();
				_activeCts = null;
			}
		}
	}
}
