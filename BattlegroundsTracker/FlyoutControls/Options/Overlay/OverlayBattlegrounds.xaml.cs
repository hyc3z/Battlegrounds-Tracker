#region

using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Hearthstone_Deck_Tracker.Annotations;
using Hearthstone_Deck_Tracker.Automation;
using Hearthstone_Deck_Tracker.BobsBuddy;
using Hearthstone_Deck_Tracker.Commands;
using Hearthstone_Deck_Tracker.HsReplay;
using Hearthstone_Deck_Tracker.Utility;
using Hearthstone_Deck_Tracker.Utility.Analytics;
using Hearthstone_Deck_Tracker.Utility.Battlegrounds;
using Hearthstone_Deck_Tracker.Utility.RemoteData;
using Hearthstone_Deck_Tracker.Windows;
using MahApps.Metro.Controls.Dialogs;

#endregion

namespace Hearthstone_Deck_Tracker.FlyoutControls.Options.Overlay
{
	/// <summary>
	/// Interaction logic for Overlay.xaml
	/// </summary>
	public partial class OverlayBattlegrounds : INotifyPropertyChanged
	{
		private bool _initialized;

		public OverlayBattlegrounds()
		{
			InitializeComponent();
			Loaded += (_, _) =>
			{
				Remote.Config.Loaded += UpdateDisabledState;
				UpdateDisabledState(Remote.Config.Data);
			};
			Unloaded += (_, _) => Remote.Config.Loaded -= UpdateDisabledState;
		}

		public event PropertyChangedEventHandler? PropertyChanged;

		[NotifyPropertyChangedInvocator]
		protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
		{
			var handler = PropertyChanged;
			handler?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}

		public double SessionRecapScaling
		{
			get { return Config.Instance.OverlaySessionRecapScaling; }
			set
			{
				if(!_initialized)
					return;
				value = Math.Round(value);
				if(value < SliderSessionRecapScaling.Minimum)
					value = SliderSessionRecapScaling.Minimum;
				else if(value > SliderSessionRecapScaling.Maximum)
					value = SliderSessionRecapScaling.Maximum;
				Config.Instance.OverlaySessionRecapScaling = value;
				Config.Save();
				Core.Overlay.UpdateScaling();
				Core.Windows.BattlegroundsSessionWindow.UpdateScaling();
				OnPropertyChanged();
			}
		}

		public void Load()
		{
			// Note: The wording on this setting is inverted!
			CheckboxShowOverlayInBackground.IsChecked = !Config.Instance.HideInBackground;
			CheckboxShowMenuOverlayInBackground.IsChecked = !Config.Instance.HideMenuOverlayInBackground;

			CheckboxEnableTier7.IsChecked = Config.Instance.EnableBattlegroundsTier7Overlay;
			CheckboxShowTier7PreLobby.IsChecked = Config.Instance.ShowBattlegroundsTier7PreLobby;
			CheckboxShowTier7PreLobby.Visibility = (HSReplayNetOAuth.AccountData?.IsTier7 ?? false) ? Visibility.Visible : Visibility.Collapsed;

			CheckboxShowTier7CompStats.IsChecked = Config.Instance.ShowBattlegroundsTier7SessionCompStats;
			CheckboxShowBattlegroundsHeroPicking.IsChecked = Config.Instance.ShowBattlegroundsHeroPicking;
			CheckboxShowBattlegroundsQuestPicking.IsChecked = Config.Instance.ShowBattlegroundsQuestPicking;
			CheckboxShowBattlegroundsGuides.IsChecked = Config.Instance.ShowBattlegroundsGuides;
			CheckboxShowBattlegroundsBrowser.IsChecked = Config.Instance.ShowBattlegroundsBrowser;
			CheckboxShowMinionBrowserBetweenGames.IsChecked = Config.Instance.ShowMinionBrowserBetweenGames;
			CheckboxShowBattlegroundsMetaSnapshot.IsChecked = Config.Instance.ShowBattlegroundsMetaSnapshot;
			UpdateMetaSnapshotCheckboxEnabled();
			CheckboxAlwaysShowBattlegroundsTavernTier7.IsChecked = Config.Instance.AlwaysShowBattlegroundsTavernTier7;
			CheckboxShowBattlegroundsTurnCounter.IsChecked = Config.Instance.ShowBattlegroundsTurnCounter;
			CheckboxShowBattlegroundsTavernMarkers.IsChecked = Config.Instance.ShowBattlegroundsTavernMarkers;
			CheckboxAutoEnableTavernMarkersRecommended.IsChecked = Config.Instance.AutoEnableTavernMarkersRecommended;
			CheckboxShowTavernMarkersQuickGuides.IsChecked = !Config.Instance.DismissedTavernMarkerQuickQuickGuide && !Config.Instance.DismissedCompGuidesMarkerQuickGuide;
			CheckboxShowChinaModuleOverlay.IsChecked = Config.Instance.ShowChinaModuleOverlay;
			CheckboxAutoShowBattlegroundsTrinketPicking.IsChecked = Config.Instance.AutoShowBattlegroundsTrinketPicking;
			CheckboxShowChinaModuleOverlay.Visibility = Config.Instance.ShowChinaModuleOverlay != null ? Visibility.Visible : Visibility.Collapsed;

			CheckboxRunCombatSimulations.IsChecked = Config.Instance.RunBobsBuddy;
			CheckboxShowResultsDuringCombat.IsChecked = Config.Instance.ShowBobsBuddyDuringCombat;
			CheckboxShowResultsDuringShopping.IsChecked = Config.Instance.ShowBobsBuddyDuringShopping;
			CheckboxAlwaysShowAverageDamage.IsChecked = Config.Instance.AlwaysShowAverageDamage;

			CheckboxShowBgsAutomationLogOverlay.IsChecked = Config.Instance.ShowBgsAutomationLogOverlay;
			CheckboxBgsAutoRestartOnCrash.IsChecked = Config.Instance.BgsAutoRestartOnCrash;
			CheckboxBgsAutoUpgradeTurn2.IsChecked = Config.Instance.BgsAutoUpgradeTurn2;
			CheckboxBgsAutoPositioningApply.IsChecked = Config.Instance.BgsAutoPositioningApply;
			CheckboxBgsSaveMatchReviews.IsChecked = Config.Instance.BgsSaveMatchReviews;

			// Migrate untouched legacy OpenAI defaults to DeepSeek Flash when no API key was configured.
			if(string.IsNullOrWhiteSpace(Config.Instance.BgsLlmApiKey)
				&& Config.Instance.BgsLlmBaseUrl == "https://api.openai.com/v1"
				&& Config.Instance.BgsLlmModel == "gpt-4o-mini")
			{
				Config.Instance.BgsLlmBaseUrl = "https://api.deepseek.com/v1";
				Config.Instance.BgsLlmModel = "deepseek-flash";
				Config.Save();
			}

			TextBoxLlmBaseUrl.Text = Config.Instance.BgsLlmBaseUrl;
			PasswordBoxLlmApiKey.Password = Config.Instance.BgsLlmApiKey;
			TextBoxLlmModel.Text = Config.Instance.BgsLlmModel;
			CheckboxBgsLlmAutoAdvise.IsChecked = Config.Instance.BgsLlmAutoAdviseOnTurnStart;

			CheckboxShowSessionRecap.IsChecked = Config.Instance.ShowSessionRecap;
			CheckboxShowMinionsAvailable.IsChecked = Config.Instance.ShowSessionRecapMinionsAvailable;
			CheckboxShowMinionsBanned.IsChecked = Config.Instance.ShowSessionRecapMinionsBanned;
			CheckboxShowStartCurrentMMR.IsChecked = Config.Instance.ShowSessionRecapStartCurrentMMR;
			CheckboxShowLatestGames.IsChecked = Config.Instance.ShowSessionRecapLatestGames;
			CheckboxShowBattlegroundsGlobalStats.IsChecked = Config.Instance.ShowBattlegroundsGlobalStats;
			CheckboxShowSessionRecapBetweenGames.IsChecked = Config.Instance.ShowSessionRecapBetweenGames;
			CheckboxShowExternalWindow.IsChecked = Config.Instance.BattlegroundsSessionRecapWindowOnStart;

			ConfigWrapper.ShowBattlegroundsHeroPickingChanged += () =>
				CheckboxShowBattlegroundsHeroPicking.IsChecked = Config.Instance.ShowBattlegroundsHeroPicking;
			ConfigWrapper.AutoEnableTavernMarkersRecommendedChanged += () =>
				CheckboxAutoEnableTavernMarkersRecommended.IsChecked = Config.Instance.AutoEnableTavernMarkersRecommended;
			ConfigWrapper.DismissedTavernMarkerQuickGuideChanged += () =>
				CheckboxShowTavernMarkersQuickGuides.IsChecked = !Config.Instance.DismissedTavernMarkerQuickQuickGuide && !Config.Instance.DismissedCompGuidesMarkerQuickGuide;
			ConfigWrapper.DismissedCompGuidesMarkerQuickGuideChanged += () =>
				CheckboxShowTavernMarkersQuickGuides.IsChecked = !Config.Instance.DismissedTavernMarkerQuickQuickGuide && !Config.Instance.DismissedCompGuidesMarkerQuickGuide;
			_initialized = true;
		}

		private void UpdateDisabledState(RemoteData.Config? config)
		{
			var buddy = config?.BobsBuddy;
			var message = buddy?.Disabled == true ? "战斗模拟暂时不可用"
				: BobsBuddyCompatibility.RequiresUpdate(buddy?.MinRequiredVersion)
					? "请更新 Battlegrounds Tracker 以继续使用战斗模拟" : "";
			TextBobsBuddyDisabled.Text = message;
			TextBobsBuddyDisabled.Visibility = message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
		}

		// the meta snapshot only ever shows in the guides panel of the pre-lobby browser
		private void UpdateMetaSnapshotCheckboxEnabled() =>
			CheckboxShowBattlegroundsMetaSnapshot.IsEnabled = Config.Instance.ShowBattlegroundsBrowser
				&& Config.Instance.ShowBattlegroundsGuides
				&& Config.Instance.ShowMinionBrowserBetweenGames;

		private void SaveConfig(bool updateOverlay)
		{
			Config.Save();
			if(updateOverlay)
				Core.Overlay.Update(true);
		}

		private void CheckboxCheckboxShowChinaModuleOverlay_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;

			Config.Instance.ShowChinaModuleOverlay = true;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
			{
				Core.Overlay.ChinaModulePanel.Visibility = Visibility.Visible;
				Core.Overlay.UpdateBgsAutomationLogPanel();
			}
		}

		private void CheckboxCheckboxShowChinaModuleOverlay_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;

			Config.Instance.ShowChinaModuleOverlay = false;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
			{
				Core.Overlay.ChinaModulePanel.Visibility = Visibility.Collapsed;
				Core.Overlay.UpdateBgsAutomationLogPanel();
			}
		}

		private void CheckboxShowBgsAutomationLogOverlay_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBgsAutomationLogOverlay = true;
			SaveConfig(true);
			Core.Overlay.UpdateBgsAutomationLogPanel();
		}

		private void CheckboxShowBgsAutomationLogOverlay_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBgsAutomationLogOverlay = false;
			SaveConfig(true);
			Core.Overlay.UpdateBgsAutomationLogPanel();
		}

		private void CheckboxBgsAutoUpgradeTurn2_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsAutoUpgradeTurn2 = true;
			SaveConfig(false);
		}

		private void CheckboxBgsAutoUpgradeTurn2_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsAutoUpgradeTurn2 = false;
			SaveConfig(false);
		}

		private void CheckboxBgsAutoPositioningApply_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsAutoPositioningApply = true;
			SaveConfig(false);
		}

		private void CheckboxBgsAutoPositioningApply_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsAutoPositioningApply = false;
			SaveConfig(false);
		}

		private void CheckboxBgsAutoRestartOnCrash_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsAutoRestartOnCrash = true;
			SaveConfig(false);
		}

		private void CheckboxBgsAutoRestartOnCrash_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsAutoRestartOnCrash = false;
			SaveConfig(false);
		}

		private void CheckboxBgsSaveMatchReviews_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsSaveMatchReviews = true;
			SaveConfig(false);
		}

		private void CheckboxBgsSaveMatchReviews_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsSaveMatchReviews = false;
			SaveConfig(false);
		}

		private void BtnOpenMatchReviews_Click(object sender, RoutedEventArgs e)
			=> BattlegroundsMatchRecorder.OpenReviewsFolder();

		private void TextBoxLlmSettings_LostFocus(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsLlmBaseUrl = TextBoxLlmBaseUrl.Text.Trim();
			Config.Instance.BgsLlmModel = TextBoxLlmModel.Text.Trim();
			SaveConfig(false);
		}

		private void PasswordBoxLlmApiKey_LostFocus(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsLlmApiKey = PasswordBoxLlmApiKey.Password.Trim();
			SaveConfig(false);
		}

		private void CheckboxBgsLlmAutoAdvise_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsLlmAutoAdviseOnTurnStart = true;
			SaveConfig(false);
		}

		private void CheckboxBgsLlmAutoAdvise_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.BgsLlmAutoAdviseOnTurnStart = false;
			SaveConfig(false);
		}

		private async void BtnTestLlmConnection_Click(object sender, RoutedEventArgs e)
		{
			Config.Instance.BgsLlmBaseUrl = TextBoxLlmBaseUrl.Text.Trim();
			Config.Instance.BgsLlmApiKey = PasswordBoxLlmApiKey.Password.Trim();
			Config.Instance.BgsLlmModel = TextBoxLlmModel.Text.Trim();
			SaveConfig(false);

			BtnTestLlmConnection.IsEnabled = false;
			TextBlockLlmTestResult.Text = "正在测试连接...";
			try
			{
				var result = await LlmAdvisorClient.TestConnectionAsync(
					Config.Instance.BgsLlmBaseUrl,
					Config.Instance.BgsLlmApiKey,
					Config.Instance.BgsLlmModel,
					CancellationToken.None);
				TextBlockLlmTestResult.Text = result.Success
					? $"连接成功 ({result.ElapsedMs / 1000.0:0.1}s)：{result.Content}"
					: result.Content;
			}
			finally
			{
				BtnTestLlmConnection.IsEnabled = true;
			}
		}

		private void CheckboxShowOverlayInBackground_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			// Note: The wording on this setting is inverted!
			Config.Instance.HideInBackground = false;
			SaveConfig(true);
		}

		private void CheckboxShowOverlayInBackground_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			// Note: The wording on this setting is inverted!
			Config.Instance.HideInBackground = true;
			SaveConfig(true);
		}

		private void CheckboxShowMenuOverlayInBackground_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			// Note: The wording on this setting is inverted!
			Config.Instance.HideMenuOverlayInBackground = false;
			SaveConfig(true);
		}

		private void CheckboxShowMenuOverlayInBackground_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			// Note: The wording on this setting is inverted!
			Config.Instance.HideMenuOverlayInBackground = true;
			SaveConfig(true);
		}

		private void CheckboxShowBattlegroundsHeroPicking_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsHeroPicking = true;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
			{
				Core.Overlay.BattlegroundsHeroPickingViewModel.StatsVisibility = Visibility.Visible;
				Core.Overlay.BattlegroundsHeroPowerPickingViewModel.StatsVisibility = Visibility.Visible;
			}
		}

		private void CheckboxShowBattlegroundsHeroPicking_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsHeroPicking = false;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
			{
				Core.Overlay.BattlegroundsHeroPickingViewModel.StatsVisibility = Visibility.Collapsed;
				Core.Overlay.BattlegroundsHeroPowerPickingViewModel.StatsVisibility = Visibility.Collapsed;
			}
		}

		private void CheckboxShowBattlegroundsCompStats_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTier7SessionCompStats = true;
			SaveConfig(true);
			Core.Overlay.BattlegroundsSessionViewModelVM.UpdateCompositionStatsVisibility();
		}

		private void CheckboxShowBattlegroundsCompStats_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTier7SessionCompStats = false;
			SaveConfig(true);
			Core.Overlay.BattlegroundsSessionViewModelVM.UpdateCompositionStatsVisibility();
		}

		private void CheckboxShowBattlegroundsQuestPicking_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsQuestPicking = true;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.BattlegroundsQuestPickingViewModel.Visibility = Visibility.Visible;
		}

		private void CheckboxShowBattlegroundsQuestPicking_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsQuestPicking = false;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.BattlegroundsQuestPickingViewModel.Visibility = Visibility.Collapsed;
		}

		private void CheckboxAutoShowBattlegroundsTrinketPicking_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.AutoShowBattlegroundsTrinketPicking = true;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.BattlegroundsTrinketPickingViewModel.StatsVisibility = Visibility.Visible;
		}

		private void CheckboxAutoShowBattlegroundsTrinketPicking_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.AutoShowBattlegroundsTrinketPicking = false;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.BattlegroundsTrinketPickingViewModel.StatsVisibility = Visibility.Collapsed;
		}

		private void CheckboxShowBattlegroundsGuides_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsGuides = true;
			SaveConfig(true);
			UpdateMetaSnapshotCheckboxEnabled();
			Core.Overlay.UpdateBgsTopBarContent();
		}

		private void CheckboxShowBattlegroundsGuides_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsGuides = false;
			SaveConfig(true);
			UpdateMetaSnapshotCheckboxEnabled();
			Core.Overlay.UpdateBgsTopBarContent();
		}

		private void CheckboxShowBattlegroundsBrowser_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsBrowser = true;
			SaveConfig(true);
			UpdateMetaSnapshotCheckboxEnabled();
			if(Core.Game.IsBattlegroundsMatch)
			{
				Core.Overlay.UpdateBgsTopBarContent();
				Core.Overlay.UpdateBgsMinionPinningVisibility();
			}
			else
				Core.Overlay.UpdateBattlegroundsGuidesPreLobbyVisibility();
		}

		private void CheckboxShowBattlegroundsBrowser_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsBrowser = false;
			SaveConfig(true);
			UpdateMetaSnapshotCheckboxEnabled();
			if(Core.Game.IsBattlegroundsMatch)
			{
				Core.Overlay.UpdateBgsTopBarContent();
				Core.Overlay.UpdateBgsMinionPinningVisibility();
			}
			else
				Core.Overlay.UpdateBattlegroundsGuidesPreLobbyVisibility();
		}

		private void CheckboxShowMinionBrowserBetweenGames_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowMinionBrowserBetweenGames = true;
			SaveConfig(true);
			UpdateMetaSnapshotCheckboxEnabled();
			Core.Overlay.UpdateBattlegroundsGuidesPreLobbyVisibility();
		}

		private void CheckboxShowMinionBrowserBetweenGames_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowMinionBrowserBetweenGames = false;
			SaveConfig(true);
			UpdateMetaSnapshotCheckboxEnabled();
			Core.Overlay.UpdateBattlegroundsGuidesPreLobbyVisibility();
		}

		private void CheckboxShowBattlegroundsMetaSnapshot_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsMetaSnapshot = true;
			SaveConfig(false);
			Core.Overlay.BattlegroundsGuidesTabsViewModel.UpdateMetaSnapshotVisibility();
		}

		private void CheckboxShowBattlegroundsMetaSnapshot_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsMetaSnapshot = false;
			SaveConfig(false);
			Core.Overlay.BattlegroundsGuidesTabsViewModel.UpdateMetaSnapshotVisibility();
		}

		private void CheckboxAlwaysShowBattlegroundsTavernTier7_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.AlwaysShowBattlegroundsTavernTier7 = true;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.BattlegroundsMinionsVM.UpdateTavernTier7Visibility();
		}

		private void CheckboxAlwaysShowBattlegroundsTavernTier7_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.AlwaysShowBattlegroundsTavernTier7 = false;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.BattlegroundsMinionsVM.UpdateTavernTier7Visibility();
		}

		private void CheckboxShowBattlegroundsTurnCounter_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTurnCounter = true;
			SaveConfig(true);
			Core.Overlay.UpdateBgsTopBarContent();
		}

		private void CheckboxShowBattlegroundsTurnCounter_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTurnCounter = false;
			SaveConfig(true);
			Core.Overlay.UpdateBgsTopBarContent();
		}

		private void CheckboxShowBattlegroundsTavernMarkers_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTavernMarkers = true;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.UpdateBgsMinionPinningVisibility();
		}

		private void CheckboxShowBattlegroundsTavernMarkers_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTavernMarkers = false;
			SaveConfig(true);
			if(Core.Game.IsBattlegroundsMatch)
				Core.Overlay.UpdateBgsMinionPinningVisibility();
		}

		private void CheckboxAutoEnableTavernMarkersRecommended_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			ConfigWrapper.AutoEnableTavernMarkersRecommended = true;
		}

		private void CheckboxAutoEnableTavernMarkersRecommended_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			ConfigWrapper.AutoEnableTavernMarkersRecommended = false;
		}

		private void CheckboxShowTavernMarkersQuickGuides_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			ConfigWrapper.DismissedTavernMarkerQuickGuide = false;
			ConfigWrapper.DismissedCompGuidesMarkerQuickGuide = false;
			Core.Overlay.ShowQuickGuide();
		}

		private void CheckboxShowTavernMarkersQuickGuides_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			if(CheckboxShowTavernMarkersQuickGuides.IsMouseOver || CheckboxShowTavernMarkersQuickGuides.IsKeyboardFocused)
			{
				ConfigWrapper.DismissedTavernMarkerQuickGuide = true;
				ConfigWrapper.DismissedCompGuidesMarkerQuickGuide = true;
			}
		}

		private void CheckboxRunCombatSimulations_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.RunBobsBuddy = true;
			SaveConfig(true);
			Core.Overlay.UpdateBobsBuddyPanelVisibility();
			Influx.OnBobsBuddyEnabledChanged(true);
		}

		private void CheckboxRunCombatSimulations_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.RunBobsBuddy = false;
			SaveConfig(true);
			Core.Overlay.UpdateBobsBuddyPanelVisibility();
			Influx.OnBobsBuddyEnabledChanged(false);
		}

		private void CheckboxShowResultsDuringCombat_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBobsBuddyDuringCombat = true;
			SaveConfig(true);
		}

		private void CheckboxShowResultsDuringCombat_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBobsBuddyDuringCombat = false;
			SaveConfig(true);
		}

		private void CheckboxShowResultsDuringShopping_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBobsBuddyDuringShopping = true;
			SaveConfig(true);
		}

		private void CheckboxShowResultsDuringShopping_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBobsBuddyDuringShopping = false;
			SaveConfig(true);
		}

		private void CheckboxAlwaysShowAverageDamage_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.AlwaysShowAverageDamage = true;
			Core.Overlay.BobsBuddyDisplay.AttemptToExpandAverageDamagePanels(false, false);
			SaveConfig(true);
		}

		private void CheckboxAlwaysShowAverageDamage_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.AlwaysShowAverageDamage = false;
			Core.Overlay.BobsBuddyDisplay.ShowAverageDamagesPanels(false);
			SaveConfig(true);
		}

		private void OverlayHelpButtonClick(object sender, RoutedEventArgs e)
		{
			e.Handled = true;
			Core.MainWindow.ActivateWindow();
		}

		private void CheckboxShowSessionRecap_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecap = true;
			UpdateSessionRecap(true);
			SaveConfig(true);

			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
			Core.Overlay.UpdateBattlegroundsSessionVisibility();
			Influx.OnSessionRecapEnabledChanged(true);
		}

		private void CheckboxShowSessionRecap_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecap = false;
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
			Core.Overlay.UpdateBattlegroundsSessionVisibility();
			Influx.OnSessionRecapEnabledChanged(false);
		}

		private void CheckboxShowSessionRecapBetweenGames_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapBetweenGames = true;
			SaveConfig(true);
			Core.Overlay.UpdateBattlegroundsSessionVisibility();
		}

		private void CheckboxShowSessionRecapBetweenGames_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapBetweenGames = false;
			SaveConfig(true);
			Core.Overlay.UpdateBattlegroundsSessionVisibility();
		}

		private void CheckboxShowMinionsAvailable_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapMinionsAvailable = true;
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowMinionsAvailable_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapMinionsAvailable = false;
			UpdateSessionRecap();
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowMinionsBanned_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapMinionsBanned = true;
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowMinionsBanned_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapMinionsBanned = false;
			UpdateSessionRecap();
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowStartCurrentMMR_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapStartCurrentMMR = true;
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowStartCurrentMMR_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapStartCurrentMMR = false;
			UpdateSessionRecap();
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowLatestGames_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapLatestGames = true;
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowLatestGames_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowSessionRecapLatestGames = false;
			UpdateSessionRecap();
			SaveConfig(true);
			Core.Game.BattlegroundsSessionViewModel.UpdateSectionsVisibilities();
		}

		private void CheckboxShowBattlegroundsGlobalStats_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsGlobalStats = true;
			SaveConfig(true);
			Core.Overlay.UpdateBattlegroundsSessionVisibility();
		}

		private void CheckboxShowBattlegroundsGlobalStats_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsGlobalStats = false;
			SaveConfig(true);
			Core.Overlay.UpdateBattlegroundsSessionVisibility();
		}

		private void CheckboxShowExternalWindow_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Core.Windows.BattlegroundsSessionWindow.Show();
			Core.Windows.BattlegroundsSessionWindow.Activate();
			Config.Instance.BattlegroundsSessionRecapWindowOnStart = true;
			UpdateSessionRecap(true);
			Config.Save();
		}

		private void CheckboxShowExternalWindow_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Core.Windows.BattlegroundsSessionWindow.Hide();
			Config.Instance.BattlegroundsSessionRecapWindowOnStart = false;
			Config.Save();
		}

		private void TextBoxSessionRecapScaling_OnPreviewTextInput(object sender, TextCompositionEventArgs e)
		{
			if(!char.IsDigit(e.Text, e.Text.Length - 1))
				e.Handled = true;
		}

		public ICommand ResetSessionCommand => new Command(async () =>
		{
			if(this.ParentMainWindow() is not { } window)
				return;
			var result = await window.ShowMessageAsync(
				"重置本时段战绩",
				"确定要清空本时段的对局战绩并重置起始分数吗？",
				MessageDialogStyle.AffirmativeAndNegative,
				new MessageDialogs.Settings { AffirmativeButtonText = "重置", NegativeButtonText = "取消" }
			);
			if(result != MessageDialogResult.Affirmative)
				return;

			BattlegroundsLastGames.Instance.Reset();
			Core.Game.BattlegroundsSessionViewModel.Update();
		});

		private async void BtnUnlockOverlay_Click(object sender, RoutedEventArgs e)
		{
			if(User32.GetHearthstoneWindow() == IntPtr.Zero)
				return;
			BtnUnlockOverlay.Content = await Core.Overlay.UnlockUi(true) ? "锁定" : "解锁";
		}

		private async void BtnResetOverlay_Click(object sender, RoutedEventArgs e)
		{
			if(this.ParentMainWindow() is not { } window)
				return;
			var result = await window.ShowMessageAsync(
				"重置面板位置",
				"确定要将对局战绩面板的位置重置为默认吗？",
				MessageDialogStyle.AffirmativeAndNegative,
				new MessageDialogs.Settings { AffirmativeButtonText = "重置", NegativeButtonText = "取消" });
			if(result != MessageDialogResult.Affirmative)
				return;

			if((string)BtnUnlockOverlay.Content == "锁定")
			{
				await Core.Overlay.UnlockUi(true);
				BtnUnlockOverlay.Content = "解锁";
			}

			Config.Instance.Reset(nameof(Config.SessionRecapTop));
			Config.Instance.Reset(nameof(Config.SessionRecapLeft));
			SaveConfig(true);
		}

		private void CheckboxEnableTier7_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.EnableBattlegroundsTier7Overlay = true;
			SaveConfig(true);
			Core.Overlay.UpdateTier7PreLobbyVisibility();
			Core.Overlay.BattlegroundsSessionViewModelVM.UpdateCompositionStatsVisibility();
		}

		private void CheckboxEnableTier7_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.EnableBattlegroundsTier7Overlay = false;
			SaveConfig(true);
			Core.Overlay.UpdateTier7PreLobbyVisibility();
			Core.Overlay.BattlegroundsSessionViewModelVM.UpdateCompositionStatsVisibility();
		}

		private void CheckboxShowTier7PreLobby_Checked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTier7PreLobby = true;
			SaveConfig(true);
			Core.Overlay.UpdateTier7PreLobbyVisibility();
		}

		private void CheckboxShowTier7PreLobby_Unchecked(object sender, RoutedEventArgs e)
		{
			if(!_initialized)
				return;
			Config.Instance.ShowBattlegroundsTier7PreLobby = false;
			SaveConfig(true);
			Core.Overlay.UpdateTier7PreLobbyVisibility();
		}

		private void UpdateSessionRecap(bool changedVisibility = false)
		{

			if(
				!Config.Instance.ShowSessionRecapMinionsAvailable &&
				!Config.Instance.ShowSessionRecapMinionsBanned &&
				!Config.Instance.ShowSessionRecapStartCurrentMMR &&
				!Config.Instance.ShowSessionRecapLatestGames
			)
			{
				if(changedVisibility)
				{
					CheckboxShowMinionsBanned.IsChecked = true;
					CheckboxShowStartCurrentMMR.IsChecked = true;
					CheckboxShowLatestGames.IsChecked = true;
				}
				else
				{
					CheckboxShowSessionRecap.IsChecked = false;
					CheckboxShowExternalWindow.IsChecked = false;
				}
			}
		}
	}
}
