using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using GabLuchi.Models;
using GabLuchi.Resources;
using GabLuchi.Services;
using GabLuchi.ViewModels;
using GabLuchi.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GabLuchi;

public partial class App : Application
{
	private readonly IHost _host;

	private readonly SemaphoreSlim _updateFlowGate = new SemaphoreSlim(1, 1);

	internal static Func<Task>? RunUpdateFlow;

	private bool _isShuttingDown;

	private UpdateService Updates => _host.Services.GetRequiredService<UpdateService>();

	public App()
	{
		_host = new HostBuilder()
			.ConfigureLogging(delegate(ILoggingBuilder logging)
			{
				logging.AddDebug();
			})
			.ConfigureServices(delegate(IServiceCollection services)
		{
			services.AddSingleton<SettingsService>();
			services.AddSingleton<LicenseService>();
			services.AddSingleton<CacheService>();
			services.AddSingleton<AuthService>();
			services.AddSingleton<SteamService>();
			services.AddSingleton<SteamAppListCache>();
			services.AddSingleton<SearchIndexService>();
			services.AddSingleton<SteamAppInfoCache>();
			services.AddSingleton<CoverCache>();
			services.AddSingleton<ToastService>();
			services.AddSingleton<SteamDepotInfo>();
			services.AddSingleton<LuaDlcEnricher>();
			services.AddSingleton<LuaInstaller>();
			services.AddSingleton<SteamLibraryService>();
			services.AddSingleton<SteamOwnershipService>();
			services.AddSingleton<DemolishService>();
			services.AddSingleton<AnalyticsService>();
			services.AddSingleton<GithubProxy>();
			services.AddSingleton<HardwareAppIdService>();
			services.AddSingleton<SteamlessService>();
			services.AddSingleton<GoldbergService>();
			services.AddSingleton<SteamApiCheckBypassService>();
			services.AddSingleton<RestoreService>();
			services.AddSingleton<CloudRedirectService>();
			services.AddSingleton<UnlockerService>();
			services.AddSingleton<DefenderService>();
			services.AddSingleton<PluginInstallerService>();
			services.AddTransient<DropInstallViewModel>();
			services.AddSingleton<GabLuchiApiClient>();
			services.AddSingleton<ManifestDownloader>();
			services.AddSingleton<FixRepository>();
			services.AddSingleton<WalftechFixService>();
			services.AddSingleton<HubcapService>();
			services.AddSingleton<ManifestPreCacheService>();
			services.AddSingleton<UpdateService>();
			services.AddSingleton<PluginAddService>();
		services.AddSingleton<CompanionService>();
		services.AddSingleton<DepotDownloaderModService>();
		services.AddSingleton<MultiplayerFixService>();
		services.AddSingleton<OnlineFixService>();
		services.AddSingleton<GitHubFixService>();
		services.AddSingleton<ConnectRelayService>();
		services.AddSingleton<LobbyBrowserService>();
			services.AddSingleton<CrackFixService>();
			services.AddSingleton<SteamRipService>();
		services.AddSingleton<SmokeApiUnlocker>();
		services.AddSingleton<CreamApiUnlocker>();
		services.AddSingleton<UplayR1Unlocker>();
		services.AddSingleton<UplayR2Unlocker>();
		services.AddSingleton<DlcUnlockerManager>();
		services.AddSingleton<GameHealthService>();
		services.AddSingleton<BackgroundHealthScanner>();
		services.AddHostedService((IServiceProvider sp) => sp.GetRequiredService<BackgroundHealthScanner>());
		services.AddSingleton<SmartDlcService>();
		services.AddSingleton<QuickFixService>();
		services.AddSingleton<RuntimeCheckerService>();
			services.AddSingleton<ForceUpdateService>();
		services.AddHostedService((IServiceProvider sp) => sp.GetRequiredService<ForceUpdateService>());
		services.AddSingleton<UsageService>();
		services.AddSingleton<AnnouncementService>();
		services.AddHostedService((IServiceProvider sp) => sp.GetRequiredService<CompanionService>());
			services.AddSingleton<HttpServerService>();
			services.AddHostedService((IServiceProvider sp) => sp.GetRequiredService<HttpServerService>());
			services.AddSingleton<CefInjectorService>();
			services.AddHostedService((IServiceProvider sp) => sp.GetRequiredService<CefInjectorService>());
			services.AddSingleton<DownloadViewModel>();
			services.AddSingleton<SettingsViewModel>();
			services.AddSingleton<ManageViewModel>();
			services.AddSingleton<HomeViewModel>();
			services.AddSingleton<ModeViewModel>();
			services.AddSingleton<FixesViewModel>();
		services.AddSingleton<PluginViewModel>();
		services.AddSingleton<OlderVersionViewModel>();
		services.AddSingleton<MultiplayerFixViewModel>();
			services.AddSingleton<CrackFixViewModel>();
			services.AddSingleton<DownloadGamesViewModel>();
		services.AddSingleton<DlcUnlockerViewModel>();
		services.AddSingleton<GameHealthViewModel>();
		services.AddSingleton<SmartDlcViewModel>();
	services.AddSingleton<OnboardingViewModel>();
	services.AddSingleton<LicenseGateViewModel>();
	services.AddSingleton<MainViewModel>();
			services.AddSingleton<HomeView>();
			services.AddSingleton<DownloadView>();
			services.AddSingleton<ManageView>();
			services.AddSingleton<ModeView>();
			services.AddSingleton<FixesView>();
		services.AddSingleton<PluginView>();
		services.AddSingleton<OlderVersionView>();
		services.AddSingleton<MultiplayerFixView>();
			services.AddSingleton<CrackFixView>();
			services.AddSingleton<DownloadGamesView>();
		services.AddSingleton<DlcUnlockerView>();
		services.AddSingleton<GameHealthView>();
		services.AddSingleton<SmartDlcView>();
	services.AddSingleton<SettingsView>();
	services.AddSingleton<LicenseGateView>();
		services.AddSingleton<MainWindow>();
		}).Build();
	}

	private async Task RunUpdateFlowAsync()
	{
		if (!_updateFlowGate.Wait(0))
		{
			return;
		}
		try
		{
			try
			{
				await Updates.CheckAndStageAsync();
			}
			catch
			{
			}
			if (Updates.HasStagedUpdate)
			{
				((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
				{
					Updates.ApplyAndRestart(new string[1] { "--minimized" });
				});
				return;
			}
			if (Updates.BackendSaysUpdateAvailable)
			{
				ToastService t = _host.Services.GetRequiredService<ToastService>();
				string ver = Updates.BackendLatestVersion;
				((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
				{
					t.Show("GabLuchi", "Update available: v" + ver + " — check GitHub or Discord for download.");
				});
			}
			try
			{
				PluginInstallerService installer = _host.Services.GetRequiredService<PluginInstallerService>();
				PluginStatus pluginStatus = await installer.GetStatusAsync(force: true);
				if (!pluginStatus.UpdateAvailable)
				{
					return;
				}
				if (!pluginStatus.DllMatches)
				{
					ToastService t = _host.Services.GetRequiredService<ToastService>();
					((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
					{
						t.Show("GabLuchi", "Updating plugin — Steam will restart.");
					});
				}
				await installer.InstallAsync(null);
			}
			catch
			{
			}
		}
		finally
		{
			_updateFlowGate.Release();
		}
	}

	protected override async void OnStartup(StartupEventArgs e)
	{
		SessionEnding += (_, _) =>
		{
			_isShuttingDown = true;
			Shutdown();
		};
		base.OnStartup(e);
		Task.Run(delegate
		{
			try
			{
				string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "GabLuchi");
				if (Directory.Exists(path))
				{
					Directory.Delete(path, recursive: true);
				}
			}
			catch
			{
			}
		});
		await _host.StartAsync();
		AgentSchedulerService.EnsureAgentRunning();
		DlcUnlockerManager dlcManager = _host.Services.GetRequiredService<DlcUnlockerManager>();
		dlcManager.Register(_host.Services.GetRequiredService<SmokeApiUnlocker>());
		dlcManager.Register(_host.Services.GetRequiredService<CreamApiUnlocker>());
		dlcManager.Register(_host.Services.GetRequiredService<UplayR1Unlocker>());
		dlcManager.Register(_host.Services.GetRequiredService<UplayR2Unlocker>());
		MainViewModel main = _host.Services.GetRequiredService<MainViewModel>();
		SettingsViewModel settingsVm = _host.Services.GetRequiredService<SettingsViewModel>();
		settingsVm.RequestSignIn = () => main.Onboarding.SignInCommand.ExecuteAsync(null);
		settingsVm.RequestRestart = RelaunchApp;
		MainWindow window = _host.Services.GetRequiredService<MainWindow>();
		settingsVm.RequestShowWindow = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)window.ShowAndActivate);
		};
		if (Program.ShowWindowSignal != null)
		{
			ThreadPool.RegisterWaitForSingleObject(Program.ShowWindowSignal, delegate
			{
				((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
				{
					string text = ProtocolService.TryReadPending();
					if (text == null || !ProtocolService.Parse(text).Silent)
					{
						window.ShowAndActivate();
					}
					if (text != null)
					{
						HandleProtocolUrl(text);
					}
				});
			}, null, -1, executeOnlyOnce: false);
		}
		if (Program.RecheckUpdatesSignal != null)
		{
			ThreadPool.RegisterWaitForSingleObject(Program.RecheckUpdatesSignal, delegate
			{
				RunUpdateFlowAsync();
			}, null, -1, executeOnlyOnce: false);
		}
		RunUpdateFlow = RunUpdateFlowAsync;
		ToastService toast = _host.Services.GetRequiredService<ToastService>();
		toast.Attach(window.RootSnackbar);
		settingsVm.RequestRestartPrompt = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
			{
				toast.ShowAction(Strings.Lang_Changed_Title, Strings.Lang_Changed_Body, Strings.Lang_Changed_Restart, delegate
				{
					settingsVm.RequestRestart?.Invoke();
				});
			});
		};
		DownloadViewModel download = _host.Services.GetRequiredService<DownloadViewModel>();
		ManageViewModel manage = _host.Services.GetRequiredService<ManageViewModel>();
		manage.NavigateToAdd = delegate(long appId)
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
			{
				window.NavigateToAdd();
				download.SeedSearch(appId);
			});
		};
		Action<long> navigateToGame = delegate(long appId)
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
			{
				window.NavigateToManage();
				manage.OpenDetailForAppIdAsync(appId);
			});
		};
		HomeViewModel home = _host.Services.GetRequiredService<HomeViewModel>();
		home.NavigateToGame = navigateToGame;
		download.NavigateToGame = navigateToGame;
		home.NavigateToPlugin = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)window.NavigateToPlugin);
		};
		home.NavigateToManage = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)window.NavigateToManage);
		};
		home.NavigateToSettings = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)window.NavigateToSettings);
		};
		home.NavigateToMode = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)window.NavigateToMode);
		};
		home.NavigateToAdd = delegate
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)window.NavigateToAdd);
		};
		home.RequestSignIn = () => main.Onboarding.SignInCommand.ExecuteAsync(null);
		main.Onboarding.RefreshHome = () => ((DispatcherObject)this).Dispatcher.Invoke<Task>((Func<Task>)(() => home.LoadAsync()));
		main.LicenseGate.PostActivationRefresh = () => ((DispatcherObject)this).Dispatcher.Invoke<Task>((Func<Task>)(() => home.LoadAsync()));
		LuaInstaller requiredService = _host.Services.GetRequiredService<LuaInstaller>();
		SteamAppInfoCache appInfo = _host.Services.GetRequiredService<SteamAppInfoCache>();
		requiredService.Installed += delegate(long appId)
		{
			((DispatcherObject)this).Dispatcher.InvokeAsync<Task>((Func<Task>)async delegate
			{
				manage.LoadAsync();
				await home.RefreshLibraryAsync();
				if (await appInfo.EnsureFullDetailsAsync(appId))
				{
					await home.RefreshLibraryAsync();
				}
			});
		};
		string url = Program.StartupUrl ?? ProtocolService.TryReadPending();
		bool flag = (url != null && ProtocolService.Parse(url).Silent) || Program.StartMinimized;

		TrayIconHelper.ShowRequested += delegate
		{
			Dispatcher.Invoke((Action)delegate
			{
				window.ShowAndActivate();
				TrayIconHelper.Dispose();
			});
		};
		TrayIconHelper.ExitRequested += delegate
		{
			Dispatcher.Invoke((Action)Shutdown);
		};
		window.Closing += (sender, e) =>
		{
			if (_isShuttingDown)
			{
				TrayIconHelper.Dispose();
				return;
			}
			e.Cancel = true;
			window.Hide();
			TrayIconHelper.Initialize();
		};

		if (flag)
		{
			TrayIconHelper.Initialize();
		}
		else
		{
			window.Show();
			CacheService requiredService2 = _host.Services.GetRequiredService<CacheService>();
			if (Program.FirstRun)
			{
				await RunFirstRunAutoInstallAsync();
			}
			if (!requiredService2.OnboardingComplete)
			{
				UnlockerService requiredService3 = _host.Services.GetRequiredService<UnlockerService>();
				PluginInstallerService requiredService4 = _host.Services.GetRequiredService<PluginInstallerService>();
				bool flag2;
			switch (requiredService3.SelectedMode)
			{
			case UnlockerMode.OpenSteamTools:
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
				if (flag2 && requiredService4.IsInstalledLocally())
				{
					requiredService2.OnboardingComplete = true;
				}
				else
				{
					main.Onboarding.IsOpen = true;
				}
			}
		}
		if (url != null)
		{
			HandleProtocolUrl(url);
		}
		RunUpdateFlowAsync();
		_ = AutoUpdateOstAsync();
		_host.Services.GetRequiredService<HardwareAppIdService>().EnsureFreshAsync();
		_ = CheckDemolishOnStartupAsync();
		_ = CheckForceUpdateOnStartupAsync();
		_ = ValidateTierOnStartupAsync();
		_ = _host.Services.GetRequiredService<AnnouncementService>().FetchAsync();
		EnsureStartupRegistered();
		AgentSchedulerService.Register();
		UpdaterSchedulerService.Register();
	}

	private static void EnsureStartupRegistered()
	{
		try
		{
			string? exePath = Environment.ProcessPath;
			if (exePath == null) return;
			using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
			key.SetValue("GabLuchi", "\"" + exePath + "\" --minimized");
		}
		catch { }
	}

	private async Task CheckForceUpdateOnStartupAsync()
	{
		try
		{
			string endpoint = Config.KeyCheckerBase.TrimEnd('/') + "/api/update-check";
			using var http = new System.Net.Http.HttpClient { Timeout = System.TimeSpan.FromSeconds(10) };
			string response = await http.GetStringAsync(endpoint);
			using var doc = System.Text.Json.JsonDocument.Parse(response);
			if (doc.RootElement.TryGetProperty("forceUpdate", out var el) && el.GetBoolean())
			{
				RunUpdateFlowAsync();
			}
		}
		catch { }
	}

	private async Task AutoUpdateOstAsync()
	{
		try
		{
			UnlockerService unlocker = _host.Services.GetRequiredService<UnlockerService>();
			if (unlocker.SelectedMode != UnlockerMode.OpenSteamTools) return;
			var state = await unlocker.GetStateAsync(UnlockerMode.OpenSteamTools);
			if (state.Status != ModeStatus.UpdateAvailable) return;
			var result = await unlocker.InstallAsync(UnlockerMode.OpenSteamTools);
			if (!result.Success) return;
			ToastService t = _host.Services.GetRequiredService<ToastService>();
			((System.Windows.Threading.DispatcherObject)this).Dispatcher.Invoke((Action)delegate
			{
				t.Show("GabLuchi", "OST updated to " + state.LatestVersion + " — restart Steam to apply.");
			});
		}
		catch { }
	}

	private async Task ValidateTierOnStartupAsync()
	{
		try
		{
			LicenseService license = _host.Services.GetRequiredService<LicenseService>();
			if (!license.IsActivated) return;
			UsageService usage = _host.Services.GetRequiredService<UsageService>();
			LicenseAccount? account = await license.GetAccountAsync();
			if (account?.Ok != true) return;
			string tier = account.Tier ?? "paid";
			usage.SetTier(tier, account.ExpiresAt);
			await usage.CheckUsageAsync("init");
			if (usage.IsFreeTier && usage.IsExpired)
			{
				ToastService toast = _host.Services.GetRequiredService<ToastService>();
				((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
				{
					toast.Show("Key Expired", "Your free key expired. Run /freekey on Discord for a new one.", error: true);
				});
			}
		}
		catch { }
	}

	private async Task CheckDemolishOnStartupAsync()
	{
		try
		{
			LicenseService license = _host.Services.GetRequiredService<LicenseService>();
			if (!license.IsActivated) return;
			DemolishStatus? status = await license.CheckDemolishStatusAsync();
			if (status == null) return;
			DemolishService demolish = _host.Services.GetRequiredService<DemolishService>();
			if (status.IsDemolished)
			{
				await demolish.DemolishAllGamesAsync();
			}
			else if (status.DemolishedApps.Length > 0)
			{
				foreach (long appId in status.DemolishedApps)
				{
					await demolish.DemolishAppAsync(appId);
				}
			}
		}
		catch
		{
		}
	}

	private async Task RunFirstRunAutoInstallAsync()
	{
		try
		{
			SteamService steam = _host.Services.GetRequiredService<SteamService>();
			UnlockerService unlocker = _host.Services.GetRequiredService<UnlockerService>();
			ToastService toast = _host.Services.GetRequiredService<ToastService>();
			if (!steam.IsValid)
			{
				return;
			}
			ModeState state = await unlocker.GetStateAsync(UnlockerMode.OpenSteamTools);
			if (state.Status == ModeStatus.UpToDate)
			{
				return;
			}
			await Task.Run((Action)steam.StopSteam);
			ModeInstallResult result = await unlocker.InstallAsync(UnlockerMode.OpenSteamTools);
			if (result.Success)
			{
				bool restarted = await Task.Run((Func<bool>)steam.StartSteam);
				toast.Show(Strings.Mode_Toast_Updated, restarted ? string.Format(Strings.Mode_Toast_Updated_Restarting, UnlockerMode.OpenSteamTools) : string.Format(Strings.Mode_Toast_Updated_Start, UnlockerMode.OpenSteamTools));
			}
			else
			{
				await Task.Run((Func<bool>)steam.StartSteam);
				toast.Show(Strings.Mode_Toast_InstallFailed, result.Error ?? Strings.Mode_Toast_InstallFailed_Body, error: true);
			}
		}
		catch (Exception ex)
		{
			_host.Services.GetRequiredService<ToastService>().Show(Strings.Mode_Toast_InstallFailed, ex.Message, error: true);
		}
	}

	protected override async void OnExit(ExitEventArgs e)
	{
		try
		{
			TrayIconHelper.Dispose();
			AgentSchedulerService.EnsureAgentRunning();
			await _host.StopAsync();
			_host.Dispose();
		}
		catch
		{
		}
		base.OnExit(e);
	}

	private void RelaunchApp()
	{
		try
		{
			string processPath = Environment.ProcessPath;
			if (processPath != null)
			{
				Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & start \"\" \"" + processPath + "\"")
				{
					CreateNoWindow = true,
					UseShellExecute = false
				});
			}
		}
		catch
		{
		}
		finally
		{
			Shutdown();
		}
	}

	private void HandleProtocolUrl(string url)
	{
		var (text, num, flag) = ProtocolService.Parse(url);
		if (text == null || !num.HasValue)
		{
			return;
		}
		MainWindow window = _host.Services.GetRequiredService<MainWindow>();
		DownloadViewModel requiredService = _host.Services.GetRequiredService<DownloadViewModel>();
		ManageViewModel requiredService2 = _host.Services.GetRequiredService<ManageViewModel>();
		FixesViewModel requiredService3 = _host.Services.GetRequiredService<FixesViewModel>();
		switch (text)
		{
		case "game":
			window.NavigateToAdd();
			requiredService.SeedSearch(num.Value);
			break;
		case "install":
			if (flag)
			{
				requiredService.ProtocolInstall(num.Value, delegate(string msg, bool error)
				{
				});
			}
			else
			{
				window.NavigateToAdd();
				requiredService.ProtocolInstall(num.Value);
			}
			break;
		case "manage":
			window.NavigateToManage();
			requiredService2.OpenDetailForAppIdAsync(num.Value);
			break;
		case "fix":
			window.NavigateToFixes();
			requiredService3.OpenForAppIdAsync(num.Value);
			break;
		}
	}
}
