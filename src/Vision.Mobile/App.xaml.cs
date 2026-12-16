using Vision.Mobile.Localization;
using Vision.Mobile.Services;
using Vision.Mobile.ViewModels;

namespace Vision.Mobile;

public partial class App : Application
{
	public App()
	{
		var language = Preferences.Default.Get(MainViewModel.LanguageKey, string.Empty);
		Loc.Initialize(string.IsNullOrEmpty(language) ? null : language);
		InitializeComponent();
		RequestedThemeChanged += (_, _) => ThemeService.Refresh();
		ThemeService.Apply(Preferences.Default.Get(ThemeService.PreferenceKey, 0));
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell());
		window.Resumed += (_, _) => AppState.IsForeground = true;
		window.Activated += (_, _) => AppState.IsForeground = true;
		window.Stopped += (_, _) => AppState.IsForeground = false;
		return window;
	}
}
