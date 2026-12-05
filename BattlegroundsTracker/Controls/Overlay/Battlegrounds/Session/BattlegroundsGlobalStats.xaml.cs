using System.Windows;

namespace Hearthstone_Deck_Tracker.Controls.Overlay.Battlegrounds.Session;

public partial class BattlegroundsGlobalStats
{
	public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
		nameof(CornerRadius),
		typeof(CornerRadius),
		typeof(BattlegroundsGlobalStats),
		new PropertyMetadata(new CornerRadius(5)));

	public BattlegroundsGlobalStats()
	{
		InitializeComponent();
	}

	public CornerRadius CornerRadius
	{
		get => (CornerRadius)GetValue(CornerRadiusProperty);
		set => SetValue(CornerRadiusProperty, value);
	}
}
