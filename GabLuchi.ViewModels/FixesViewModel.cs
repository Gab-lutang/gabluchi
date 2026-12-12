using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using GabLuchi.Models;
using GabLuchi.Resources;
using GabLuchi.Services;

namespace GabLuchi.ViewModels;

public class FixesViewModel : PagedListViewModel<FixGameCardVm>
{
	private readonly GabLuchiApiClient api;

	private readonly ManifestDownloader manifestDownloader;

	private readonly LuaInstaller installer;

	private readonly SteamService steam;

	private readonly SteamLibraryService library;

	private readonly CoverCache covers;

	private readonly ToastService toast;

	private readonly SettingsService settings;

	private readonly AnalyticsService _analytics;

	private readonly LicenseService licenseService;

	private readonly WalftechFixService walftech;

	private readonly HttpClient fixProxyHttp = DohHttp.CreateClient(TimeSpan.FromMinutes(5.0));

	private static readonly string InterimDownloadsFolder = Path.Combine(Path.GetTempPath(), "GabLuchi", "downloads");

	private List<FixGameCardVm> _allGames = new List<FixGameCardVm>();

	[ObservableProperty]
	private string _searchText = "";

	[ObservableProperty]
	private string? _selectedTagId;

	[ObservableProperty]
	[NotifyPropertyChangedFor("IsDetailOpen")]
	private FixGameCardVm? _selectedGame;

	[ObservableProperty]
	private bool _isLoadingFixes;

	private List<FixItemVm> _allFixes = new List<FixItemVm>();

	[ObservableProperty]
	[NotifyPropertyChangedFor("HasFixTags")]
	private string? _selectedFixTagId;

	[ObservableProperty]
	[NotifyPropertyChangedFor("NotBusy")]
	private bool _isBusy;

	[ObservableProperty]
	private double _progress;

	[ObservableProperty]
	private bool _isProgressIndeterminate;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand? refreshCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? selectTagCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<FixGameCardVm>? openGameCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? selectFixTagCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand? closeDetailCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<FixItemVm>? downloadManifestCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private AsyncRelayCommand<FixItemVm>? downloadFixCommand;

	public Func<Task>? RequestSignIn { get; set; }

	public ObservableCollection<TagPillVm> Tags { get; } = new ObservableCollection<TagPillVm>();

	public bool IsDetailOpen => SelectedGame != null;

	public ObservableCollection<FixItemVm> Fixes { get; } = new ObservableCollection<FixItemVm>();

	public ObservableCollection<TagPillVm> FixTags { get; } = new ObservableCollection<TagPillVm>();

	public bool HasFixTags => FixTags.Count > 0;

	public bool NotBusy => !IsBusy;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string SearchText
	{
		get
		{
			return _searchText;
		}
		[MemberNotNull("_searchText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_searchText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SearchText);
				_searchText = value;
				OnSearchTextChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SearchText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? SelectedTagId
	{
		get
		{
			return _selectedTagId;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_selectedTagId, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedTagId);
				_selectedTagId = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedTagId);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public FixGameCardVm? SelectedGame
	{
		get
		{
			return _selectedGame;
		}
		set
		{
			if (!EqualityComparer<FixGameCardVm>.Default.Equals(_selectedGame, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedGame);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsDetailOpen);
				_selectedGame = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedGame);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsDetailOpen);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsLoadingFixes
	{
		get
		{
			return _isLoadingFixes;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isLoadingFixes, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsLoadingFixes);
				_isLoadingFixes = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsLoadingFixes);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? SelectedFixTagId
	{
		get
		{
			return _selectedFixTagId;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_selectedFixTagId, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedFixTagId);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasFixTags);
				_selectedFixTagId = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedFixTagId);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasFixTags);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsBusy
	{
		get
		{
			return _isBusy;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isBusy, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsBusy);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NotBusy);
				_isBusy = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsBusy);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NotBusy);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public double Progress
	{
		get
		{
			return _progress;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_progress, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Progress);
				_progress = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Progress);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsProgressIndeterminate
	{
		get
		{
			return _isProgressIndeterminate;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isProgressIndeterminate, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsProgressIndeterminate);
				_isProgressIndeterminate = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsProgressIndeterminate);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RefreshCommand => refreshCommand ?? (refreshCommand = new AsyncRelayCommand(Refresh));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> SelectTagCommand => selectTagCommand ?? (selectTagCommand = new RelayCommand<string>(SelectTag));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<FixGameCardVm> OpenGameCommand => openGameCommand ?? (openGameCommand = new AsyncRelayCommand<FixGameCardVm>(OpenGame));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> SelectFixTagCommand => selectFixTagCommand ?? (selectFixTagCommand = new RelayCommand<string>(SelectFixTag));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CloseDetailCommand => closeDetailCommand ?? (closeDetailCommand = new RelayCommand(CloseDetail));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<FixItemVm> DownloadManifestCommand => downloadManifestCommand ?? (downloadManifestCommand = new AsyncRelayCommand<FixItemVm>(DownloadManifest));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<FixItemVm> DownloadFixCommand => downloadFixCommand ?? (downloadFixCommand = new AsyncRelayCommand<FixItemVm>(DownloadFix));

	public FixesViewModel(GabLuchiApiClient api, ManifestDownloader manifestDownloader, LuaInstaller installer, SteamService steam, SteamLibraryService library, CoverCache covers, ToastService toast, SettingsService settings, AnalyticsService analytics, LicenseService licenseService, WalftechFixService walftech)
	{
		this.api = api;
		this.manifestDownloader = manifestDownloader;
		this.installer = installer;
		this.steam = steam;
		this.library = library;
		this.covers = covers;
		this.toast = toast;
		this.settings = settings;
		_analytics = analytics;
		this.licenseService = licenseService;
		this.walftech = walftech;
		InitPageSize(settings.FixesPageSize);
	}

	protected override void SavePageSizeSetting(int size)
	{
		settings.FixesPageSize = size;
	}

	protected override void OnPageSliced(IReadOnlyList<FixGameCardVm> slice)
	{
		foreach (FixGameCardVm item in slice)
		{
			item.EnsureCoverAsync(covers);
		}
	}

	public async Task LoadAsync(bool force = false)
	{
		if (!force && _allGames.Count > 0)
		{
			return;
		}
		base.IsLoading = true;
		try
		{
			// lua.tools is the base catalog (1874 games, richer tags); Walftech's 52-game
			// list rides along as a merge — new games get appended, shared games gain the
			// extra fix rows and the walftech tag pills.
			Task<DenuvoListingsResponse?> listingsTask = api.GetDenuvoListingsAsync();
			Task<WalftechCatalogResponse?> walftechTask = walftech.GetCatalogAsync(force);
			DenuvoListingsResponse denuvoListingsResponse = await listingsTask;
			WalftechCatalogResponse walftechCatalog = await walftechTask;
			if (denuvoListingsResponse == null)
			{
				base.EmptyMessage = Strings.Fixes_Err_Load;
				return;
			}
			List<DenuvoGameListing> merged = denuvoListingsResponse.Games.ToList();
			(List<DenuvoGameListing> ordered, List<DenuvoTag> walftechPills) = MergeWalftechGames(walftechCatalog, merged);
			_allGames = ordered.Select((DenuvoGameListing g) => new FixGameCardVm(g)).ToList();
			Tags.Clear();
			// Walftech pills lead the row so the new filters are the first thing visible.
			foreach (DenuvoTag tag in walftechPills)
			{
				Tags.Add(new TagPillVm(tag));
			}
			foreach (DenuvoTag tag in denuvoListingsResponse.Tags)
			{
				Tags.Add(new TagPillVm(tag));
			}
			ApplyFilter();
			if (_allGames.Count == 0)
			{
				base.EmptyMessage = Strings.Fixes_Empty_None;
			}
		}
		catch
		{
			base.EmptyMessage = Strings.Fixes_Err_Load;
		}
		finally
		{
			base.IsLoading = false;
		}
	}

	/// <summary>
	/// Folds the Walftech catalog into the lua.tools game list with Walftech upfront: every
	/// catalog game (shared or exclusive) leads the list in catalog order, the rest of the
	/// lua.tools library follows untouched. Shared games keep their lua.tools identity but
	/// gain the walftech fix count and tag ids so the pills filter both worlds. Returns the
	/// ordered list plus the synthetic tag pills to add.
	/// </summary>
	private (List<DenuvoGameListing> Merged, List<DenuvoTag> Pills) MergeWalftechGames(WalftechCatalogResponse? catalog, List<DenuvoGameListing> luaGames)
	{
		List<DenuvoTag> pills = new List<DenuvoTag>();
		if (catalog == null || catalog.Games.Count == 0)
		{
			return (luaGames, pills);
		}
		Dictionary<string, DenuvoGameListing> byAppId = new Dictionary<string, DenuvoGameListing>(StringComparer.Ordinal);
		foreach (DenuvoGameListing g in luaGames)
		{
			byAppId[g.AppId] = g;
		}
		HashSet<string> seenTags = new HashSet<string>(StringComparer.Ordinal);
		List<DenuvoGameListing> walftechFirst = new List<DenuvoGameListing>();
		HashSet<string> walftechAppIds = new HashSet<string>(StringComparer.Ordinal);
		foreach (WalftechGame wfGame in catalog.Games)
		{
			if (string.IsNullOrEmpty(wfGame.AppId))
			{
				continue;
			}
			List<WalftechFixEntry> available = wfGame.Fixes.Where((WalftechFixEntry f) => f.Available).ToList();
			if (available.Count == 0)
			{
				continue;
			}
			List<DenuvoTag> wfTags = available.Select((WalftechFixEntry f) => WalftechTagFor(f.Tag)).DistinctBy((DenuvoTag t) => t.Id).ToList();
			foreach (DenuvoTag t in wfTags)
			{
				if (seenTags.Add(t.Id))
				{
					pills.Add(t);
				}
			}
			DenuvoGameListing listing;
			if (byAppId.TryGetValue(wfGame.AppId, out DenuvoGameListing? existing))
			{
				existing.FixCount += available.Count;
				foreach (DenuvoTag t in wfTags)
				{
					if (!existing.Tags.Any((DenuvoTag x) => x.Id == t.Id))
					{
						existing.Tags.Add(t);
					}
				}
				listing = existing;
			}
			else
			{
				listing = new DenuvoGameListing
				{
					AppId = wfGame.AppId,
					Name = (string.IsNullOrWhiteSpace(wfGame.Nombre) ? wfGame.AppId : wfGame.Nombre),
					HeaderImage = wfGame.Imagen,
					FixCount = available.Count,
					Tags = wfTags
				};
				byAppId[wfGame.AppId] = listing;
			}
			walftechFirst.Add(listing);
			walftechAppIds.Add(wfGame.AppId);
		}
		List<DenuvoGameListing> merged = new List<DenuvoGameListing>(walftechFirst);
		foreach (DenuvoGameListing g in luaGames)
		{
			if (!walftechAppIds.Contains(g.AppId))
			{
				merged.Add(g);
			}
		}
		return (merged, pills);
	}

	private static readonly DenuvoTag WalftechBypassTag = new DenuvoTag
	{
		Id = "wf-bypass",
		Name = "Bypass",
		Slug = "bypass",
		Color = "#f59e0b"
	};

	private static readonly DenuvoTag WalftechOnlineTag = new DenuvoTag
	{
		Id = "wf-online",
		Name = "Online",
		Slug = "online",
		Color = "#3b82f6"
	};

	private static readonly DenuvoTag WalftechOtherTag = new DenuvoTag
	{
		Id = "wf-other",
		Name = "Other",
		Slug = "other",
		Color = "#9ca3af"
	};

	private static DenuvoTag WalftechTagFor(string? tag)
	{
		return tag switch
		{
			"bypass" => WalftechBypassTag,
			"online" => WalftechOnlineTag,
			_ => WalftechOtherTag
		};
	}

	[RelayCommand]
	private Task Refresh()
	{
		return RefreshWithCooldownAsync(async delegate
		{
			if (SearchText.Length > 0)
			{
				SearchText = "";
			}
			if (SelectedTagId != null)
			{
				SelectTag(SelectedTagId);
			}
			await LoadAsync(force: true);
			toast.Show(Strings.Fixes_Toast_Refreshed_Title, string.Format(Strings.Fixes_Toast_Refreshed_Body, _allGames.Count));
		});
	}

	[RelayCommand]
	private void SelectTag(string? tagId)
	{
		SelectedTagId = ((SelectedTagId == tagId) ? null : tagId);
		foreach (TagPillVm tag in Tags)
		{
			tag.IsSelected = tag.Id == SelectedTagId;
		}
		ApplyFilter();
	}

	private void ApplyFilter()
	{
		string q = SearchText.Trim();
		IEnumerable<FixGameCardVm> enumerable = _allGames;
		string tag = SelectedTagId;
		if (tag != null)
		{
			enumerable = enumerable.Where((FixGameCardVm g) => g.TagIds.Contains(tag));
		}
		if (q.Length > 0)
		{
			enumerable = enumerable.Where((FixGameCardVm g) => g.Matches(q));
		}
		SetFiltered(enumerable);
	}

	public async Task OpenForAppIdAsync(long appId)
	{
		if (_allGames.Count == 0)
		{
			await LoadAsync();
		}
		FixGameCardVm fixGameCardVm = _allGames.FirstOrDefault((FixGameCardVm g) => g.AppId == appId.ToString());
		if (fixGameCardVm != null)
		{
			SearchText = "";
			SelectedTagId = null;
			ApplyFilter();
			await OpenGame(fixGameCardVm);
		}
	}

	[RelayCommand]
	private async Task OpenGame(FixGameCardVm game)
	{
		SelectedGame = game;
		game.EnsureCoverAsync(covers);
		Fixes.Clear();
		_allFixes = new List<FixItemVm>();
		FixTags.Clear();
		SelectedFixTagId = null;
		IsLoadingFixes = true;
		try
		{
			List<FixItemVm> rows = new List<FixItemVm>();
			try
			{
				DenuvoFixesResponse denuvoFixesResponse = await api.GetDenuvoFixesAsync(game.AppId);
				if (denuvoFixesResponse != null)
				{
					rows.AddRange(denuvoFixesResponse.Fixes.Select((DenuvoFix f) => new FixItemVm(f)));
				}
			}
			catch
			{
				// lua.tools detail is best-effort: a Walftech-only game still opens.
			}
			// Walftech rows ride first — they are the preferred (free) download source.
			WalftechGame wfGame = walftech.FindGame(game.AppId);
			if (wfGame != null)
			{
				rows.InsertRange(0, wfGame.Fixes.Where((WalftechFixEntry f) => f.Available).Select((WalftechFixEntry f) => new FixItemVm(WalftechToDenuvoFix(f, game))));
			}
			_allFixes = rows;
			if (_allFixes.Count == 0)
			{
				return;
			}
			List<DenuvoTag> list = (from t in _allFixes.SelectMany((FixItemVm f) => f.Tags)
				group t by t.Id into g
				select g.First() into t
				orderby t.Name
				select t).ToList();
			if (list.Count > 1)
			{
				foreach (DenuvoTag item in list)
				{
					FixTags.Add(new TagPillVm(item));
				}
			}
			OnPropertyChanged("HasFixTags");
			ApplyFixFilter();
		}
		catch
		{
		}
		finally
		{
			IsLoadingFixes = false;
		}
	}

	/// <summary>
	/// Projects a Walftech catalog entry into the shared fix-row shape. HasManifest is set
	/// unconditionally: every Walftech game ships a keyed lua bundle on the same S3 the
	/// manifest chain already walks, so the manifest button is honest for these rows —
	/// including games lua.tools has never heard of.
	/// </summary>
	private static DenuvoFix WalftechToDenuvoFix(WalftechFixEntry f, FixGameCardVm game)
	{
		string? description = !string.IsNullOrWhiteSpace(f.Instructions) ? f.Instructions
			: (!string.IsNullOrWhiteSpace(f.Description) ? f.Description : null);
		return new DenuvoFix
		{
			Id = f.Id,
			Title = (!string.IsNullOrWhiteSpace(f.Title) ? f.Title : (f.File ?? game.Name)),
			Description = description,
			Tags = new List<DenuvoTag> { WalftechTagFor(f.Tag) },
			HasManifest = true,
			HasFix = true,
			FixFilename = f.File,
			CreatedAt = f.UpdatedAt
		};
	}

	[RelayCommand]
	private void SelectFixTag(string? tagId)
	{
		SelectedFixTagId = ((SelectedFixTagId == tagId) ? null : tagId);
		foreach (TagPillVm fixTag in FixTags)
		{
			fixTag.IsSelected = fixTag.Id == SelectedFixTagId;
		}
		ApplyFixFilter();
	}

	private void ApplyFixFilter()
	{
		IEnumerable<FixItemVm> enumerable = _allFixes;
		string tag = SelectedFixTagId;
		if (tag != null)
		{
			enumerable = enumerable.Where((FixItemVm f) => f.Tags.Any((DenuvoTag t) => t.Id == tag));
		}
		Fixes.Clear();
		foreach (FixItemVm item in enumerable)
		{
			Fixes.Add(item);
		}
	}

	[RelayCommand]
	private void CloseDetail()
	{
		SelectedGame = null;
	}

	[RelayCommand]
	private Task DownloadManifest(FixItemVm fix)
	{
		return RunDownload(fix, "manifest");
	}

	[RelayCommand]
	private Task DownloadFix(FixItemVm fix)
	{
		return RunDownload(fix, "fix");
	}

	private async Task RunDownload(FixItemVm fix, string slot)
	{
		if (IsBusy)
		{
			return;
		}
		FixGameCardVm game = SelectedGame;
		if (game == null || !long.TryParse(game.AppId, out var appId))
		{
			return;
		}
		IsBusy = true;
		IsProgressIndeterminate = true;
		Progress = 0.0;
		try
		{
			string fallbackName = ((slot == "manifest") ? (fix.ManifestFilename ?? (game.AppId + ".zip")) : (fix.FixFilename ?? (game.AppId + "_fix.zip")));
			Progress<double?> progress = new Progress<double?>(delegate(double? p)
			{
				IsProgressIndeterminate = !p.HasValue;
				if (p.HasValue)
				{
					Progress = p.Value * 100.0;
				}
			});
			DownloadedFile file;
			string? localFix = FixRepository.Resolve(game.AppId, slot);
			if (localFix != null)
			{
				file = new DownloadedFile(localFix, Path.GetFileName(localFix));
			}
			else if (slot == "manifest")
			{
				// The old fixed source ("Ryuu" on 167.235.229.108) is gone; manifests come from
				// the same free ladder every other install walks.
				file = await manifestDownloader.DownloadManifestChainAsync(game.AppId, game.Name, progress);
				if (long.TryParse(game.AppId, out long fixesAppId)) _ = _analytics.TrackGameFetchAsync(fixesAppId, game.Name ?? "", "chain");
			}
			else
			{
				// Fix ladder: local repo cache → Walftech's free API (PoW chain, no license)
				// → LO's license proxy last, which only ever sees lua.tools fix UUIDs.
				file = await DownloadFixLadderAsync(game, fix, fallbackName, appId, progress);
			}
			if (slot == "manifest")
			{
				InstallManifest(file, appId, game.Name);
			}
			else
			{
				ApplyFix(file, appId, game.Name);
			}
		}
		catch (ApiException ex)
		{
			toast.Show(Strings.Fixes_Toast_DownloadFailed, ex.Message, error: true);
		}
		catch (Exception)
		{
			toast.Show(Strings.Fixes_Toast_DownloadFailed, Strings.Fixes_Toast_DownloadFailed_Body, error: true);
		}
		finally
		{
			IsBusy = false;
			IsProgressIndeterminate = false;
		}
	}

	/// <summary>
	/// Walks the fix sources for one appid: Walftech first (free, PoW chain, cached into the
	/// local repo on success), then LO's license proxy — but only for lua.tools fix UUIDs,
	/// since a Walftech local_* id means nothing to the worker. A Walftech-only game whose
	/// download failed therefore surfaces the Walftech error instead of a pointless proxy hop.
	/// </summary>
	private async Task<DownloadedFile> DownloadFixLadderAsync(FixGameCardVm game, FixItemVm fix, string fallbackName, long appId, IProgress<double?> progress)
	{
		ApiException? walftechError = null;
		if (walftech.FindGame(game.AppId) == null)
		{
			// Catalog missed at load time (site down, challenged): give it one fresh try
			// now that a download is actually wanted.
			await walftech.GetCatalogAsync();
		}
		WalftechGame wfGame = walftech.FindGame(game.AppId);
		if (wfGame != null)
		{
			string? wfFixId = fix.Id.StartsWith("local_", StringComparison.Ordinal)
				? fix.Id
				: wfGame.Fixes.Where((WalftechFixEntry f) => f.Available).Select((WalftechFixEntry f) => f.Id).FirstOrDefault();
			if (wfFixId != null)
			{
				try
				{
					DownloadedFile walftechFile = await walftech.DownloadFixAsync(game.AppId, wfFixId, progress);
					try
					{
						FixRepository.Save(game.AppId, "fix", walftechFile.FilePath);
					}
					catch
					{
						// A full disk or locked repo must not discard a good download.
					}
					_ = _analytics.TrackGameFetchAsync(appId, game.Name ?? "", "walftech");
					return walftechFile;
				}
				catch (Exception ex)
				{
					walftechError = (ex as ApiException) ?? new ApiException("Walftech fix download failed: " + ex.Message);
				}
			}
		}
		if (fix.Id.StartsWith("local_", StringComparison.Ordinal))
		{
			throw walftechError ?? new ApiException("The fix download failed.");
		}
		// Fix zips come from LO's license-gated proxy; the lua.tools session lives only on
		// the worker, never in this binary. Clearing FixProxyBase restores local-only.
		string proxyBase = Config.FixProxyBase;
		string licenseToken = licenseService.Token;
		if (string.IsNullOrWhiteSpace(proxyBase) || string.IsNullOrEmpty(licenseToken))
		{
			throw walftechError ?? new ApiException("Fix downloads need a licensed GabLuchi account and a configured fix proxy.");
		}
		string proxyUrl = proxyBase.TrimEnd('/') + "/fix?id=" + Uri.EscapeDataString(fix.Id) + "&slot=fix";
		return await DownloadViaProxyAsync(proxyUrl, licenseToken, fallbackName, progress);
	}

	private void InstallManifest(DownloadedFile file, long appId, string gameName)
	{
		InstallResult installResult = (file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? installer.InstallZip(file.FilePath, appId, forceLocked: true) : installer.InstallLuaFile(file.FilePath, appId, forceLocked: true));
		DeleteStaged(file.FilePath);
		if (installResult.AnyFailed)
		{
			toast.Show(Strings.Fixes_Toast_InstallFailed, installResult.Error ?? Strings.Fixes_Toast_InstallFailed_Body, error: true);
			return;
		}
		bool flag = steam.RestartSteam();
		toast.Show(Strings.Fixes_Toast_FixInstalled, flag ? string.Format(Strings.Fixes_Toast_FixInstalled_Restarting, gameName) : string.Format(Strings.Fixes_Toast_FixInstalled_Restart, gameName));
	}

	private void ApplyFix(DownloadedFile file, long appId, string gameName)
	{
		string installDir = library.GetInstallDir(appId);
		if (installDir == null)
		{
			toast.Show(Strings.Fixes_Toast_GameNotFound, string.Format(Strings.Fixes_Toast_GameNotFound_Body, gameName), error: true);
			return;
		}
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(file.FilePath);
			int num = 0;
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				if (!string.IsNullOrEmpty(entry.Name))
				{
					string text = Path.Combine(installDir, entry.FullName);
					try
					{
						Directory.CreateDirectory(Path.GetDirectoryName(text));
						entry.ExtractToFile(text, overwrite: true);
					}
					catch
					{
						num++;
					}
				}
			}
			if (num > 0)
			{
				toast.Show(Strings.Fixes_Toast_PartiallyApplied, string.Format(Strings.Fixes_Toast_PartiallyApplied_Body, num), error: true);
			}
			else
			{
				toast.Show(Strings.Fixes_Toast_FixApplied, string.Format(Strings.Fixes_Toast_FixApplied_Body, gameName));
			}
		}
		catch (Exception ex)
		{
			toast.Show(Strings.Fixes_Toast_CouldntApply, ex.Message, error: true);
		}
		finally
		{
			DeleteStaged(file.FilePath);
		}
	}

	private async Task<DownloadedFile> DownloadViaProxyAsync(string proxyUrl, string license, string fallbackName, IProgress<double?>? progress, CancellationToken ct = default)
	{
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, proxyUrl);
		request.Headers.TryAddWithoutValidation("X-GabLuchi-License", license);
		using HttpResponseMessage res = await fixProxyHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
		if (!res.IsSuccessStatusCode)
		{
			string serverError = null;
			try
			{
				serverError = await res.Content.ReadAsStringAsync(ct);
			}
			catch
			{
			}
			throw new ApiException((serverError != null && serverError.Trim().Length != 0) ? ("The fix proxy refused the request: " + serverError.Trim()) : "The fix proxy refused the request.", res.StatusCode);
		}
		string fileName = res.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? fallbackName;
		foreach (char invalid in Path.GetInvalidFileNameChars())
		{
			fileName = fileName.Replace(invalid, '_');
		}
		Directory.CreateDirectory(InterimDownloadsFolder);
		string filePath = Path.Combine(InterimDownloadsFolder, fileName);
		long? total = res.Content.Headers.ContentLength;
		await using (Stream src = await res.Content.ReadAsStreamAsync(ct))
		{
			await using (FileStream dst = File.Create(filePath))
			{
				byte[] buffer = new byte[81920];
				long written = 0L;
				while (true)
				{
					int read = await src.ReadAsync(buffer, ct);
					if (read <= 0)
					{
						break;
					}
					await dst.WriteAsync(buffer.AsMemory(0, read), ct);
					written += read;
					progress?.Report(((total.HasValue && total.GetValueOrDefault() > 0) ? new double?((double)written / (double)total.Value) : ((double?)null)));
				}
			}
		}
		return new DownloadedFile(filePath, fileName);
	}

	private static void DeleteStaged(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch
		{
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	private void OnSearchTextChanged(string value)
	{
		ApplyFilter();
	}
}
