using HearthWatcher.Providers;
using System;
using System.Threading.Tasks;

namespace HearthWatcher
{
	public class ChoicesWatcher : PollingWatcher
	{
		public delegate void ChoicesEventHandler(object sender, EventArgs.ChoicesWatcher args);

		private readonly IChoicesProvider _provider;
		private EventArgs.ChoicesWatcher? _prev;
		public bool IsShopChoiceVisible => _prev?.CurrentChoice is { IsVisible: true, IsShopChoice: true };

		public ChoicesWatcher(IChoicesProvider choicesProvider, int delay = 16) : base(delay)
		{
			_provider = choicesProvider ?? throw new ArgumentNullException(nameof(choicesProvider));
		}

		public event ChoicesEventHandler? Change;
		public event Action? ShopVisibilityChanged;

		protected override Task<bool> TickAsync()
		{
			var curr = new EventArgs.ChoicesWatcher(_provider.CurrentChoice);
			var shopChanged = IsShopChoiceVisible != (curr.CurrentChoice is { IsVisible: true, IsShopChoice: true });
			if(shopChanged || _prev == null || !curr.Equals(_prev))
			{
				_prev = curr;
				Dispatch(() =>
				{
					Change?.Invoke(this, curr);
					if(shopChanged)
						ShopVisibilityChanged?.Invoke();
				});
			}
			return Task.FromResult(false);
		}

		protected override void OnLoopEnd() => _prev = null;
	}
}
