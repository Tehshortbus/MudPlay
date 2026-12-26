using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Views.Settings;

namespace MudPlay.ViewModels.Settings;

// "Talk" tab — engine-level policy for RemoteCommandManager. Follows the
// PartySectionViewModel pattern: Apply / Discard against an in-memory edit set,
// persist as the "Talk" entry in CharacterProfile.Settings, and push the
// resulting DTO into the live engine via ApplyToServices so changes take effect
// without a profile reload.
public sealed partial class TalkSectionViewModel : SettingsSectionViewModel
{
    // The Display tab writes this record's channel colours (DisplaySectionViewModel).
    internal const string TabKey = "Talk";

    private readonly ProfileService _profile;
    private bool _suppressDirty;
    private bool _dirty;

    public override string Id => "talk";
    public override string Title => "Talk";
    public override bool IsDirty => _dirty;

    // True when a profile is loaded — editor is hidden otherwise.
    public bool HasProfile => _profile.Current is not null;

    protected override Control BuildView() => new TalkSectionView { DataContext = this };

    public override IEnumerable<string> SearchableLabels => new[]
    {
        "Talk", "Remote", "@-command", "Disallow",
        "telepaths", "gangpaths", "say", "local",
        "failure message", "party commands", "kill switch", "greet",
        "look", "look back", "looking at you", "inventory", "inspect players",
        "log conversations", "log transactions", "log lines", "chatlog", "logging",
        "conversation font", "font", "font size", "typeface",
    };

    // ----- Wired knobs -----

    [ObservableProperty] private bool _disallowAllRemoteCommands;

    [ObservableProperty] private bool _disallowPartyCommands;

    [ObservableProperty] private bool _disallowRemoteFromTelepaths;

    [ObservableProperty] private bool _disallowRemoteFromGangpaths;

    [ObservableProperty] private bool _disallowRemoteFromLocal;

    // Ticked unless the user opens the channel: it is public.
    [ObservableProperty] private bool _disallowRemoteFromBroadcast = true;

    [ObservableProperty] private bool _warnOnInvalidRemoteCommand = true;

    [ObservableProperty] private string _remoteCommandFailureMessage = "command invalid or not allowed";

    // Settings → Talk "Greet players when first met". Char-tier; default off.
    [ObservableProperty] private bool _greetPlayersWhenFirstMet;

    // Settings → Talk reactive-look toggles. Char-tier; both default off.
    [ObservableProperty] private bool _lookBackWhenLookedAt;
    [ObservableProperty] private bool _lookAtPlayersOnArrival;
    [ObservableProperty] private bool _roostCheckByTelepath;
    [ObservableProperty] private bool _questCheckByTelepath;
    [ObservableProperty] private bool _levelCheckByTelepath;
    [ObservableProperty] private bool _wealthCheckByTelepath;
    [ObservableProperty] private bool _itemsCheckByTelepath;

    // Session logging (Char-tier, default on). The two toggles persist the
    // Conversation window / Transaction history to rolling per-character files;
    // the shared cap keeps only the last N lines on disk.
    [ObservableProperty] private bool _logConversations = true;
    [ObservableProperty] private bool _logTransactions = true;
    [ObservableProperty] private int _logMaxLines = 2000;

    // ----- Conversation window typography (Char-tier) -----
    // Font family + size the Conversation window renders its rows with. The
    // default is the bundled JetBrains Mono at size 12, tagged "{default}" in
    // the pickers; a non-default pick persists as an avares:// URI (bundled) or a
    // family name (installed) plus a point size, and is read back live.
    //
    // The rows are plain wrapped text, not the terminal's fixed cell grid, so the
    // picker offers every installed font — proportional ones included — after
    // the three bundled faces, and the same size range as the terminal.
    private const string DefaultConvoFontUri =
        "avares://MudPlay/Assets/Fonts/JetBrainsMono-Regular.ttf#JetBrains Mono";
    private const double DefaultConvoFontSize = 12;

    public IReadOnlyList<FontFamilyOption> ConvoFontOptions { get; } = BuildConvoFontOptions();

    public IReadOnlyList<FontSizeOption> ConvoFontSizeOptions { get; } =
        FontSizeOption.Standard(DefaultConvoFontSize);

    [ObservableProperty] private FontFamilyOption? _selectedConvoFont;
    [ObservableProperty] private FontSizeOption? _selectedConvoFontSize;

    // Emoji / emote substitution in the conversation window (":lol:" / ":)" → emoji,
    // image emotes render inline).
    [ObservableProperty] private bool _convoShowEmotes = true;

    // ----- Custom emotes (STAGED; committed on Apply to the GLOBAL emote store) -----
    // Edits build a staged copy of the global library; Apply commits it (writes disk +
    // republishes to the conversation window) and Discard reverts. The library is shared
    // across every character, not part of this character's profile.

    public ObservableCollection<EmoteRowViewModel> UserEmotes { get; } = new();

    [ObservableProperty] private string _newEmoteShortcode = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EmotePreviewText))] private string _newEmoteEmoji = "";
    [ObservableProperty] private string? _emoteStatus;
    [ObservableProperty] private string _emoteFilter = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPendingImage), nameof(EmotePreviewText))]
    private Bitmap? _pendingImagePreview;
    [ObservableProperty] private EmoteRowViewModel? _selectedEmoteRow;

    private List<EmoteDraft> _stagedEmotes = new();
    private HashSet<string> _hiddenDefaults = new(StringComparer.OrdinalIgnoreCase);
    private string? _editingDraftId;
    private string? _pendingImagePath;

    public bool HasPendingImage => PendingImagePreview is not null;
    public string EmotePreviewText => HasPendingImage ? "" : NewEmoteEmoji;

    private static EmoteStore Store => AppServices.Current.Emotes;
    private static string EmoteTempDir => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mudplay-emote-import");

    private static Window? HostWindow =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } m } ? m : null;

    private static Bitmap? Load(string? path)
        => string.IsNullOrEmpty(path) ? null : Views.ConversationMessageInlines.LoadEmoteBitmap(path);

    // Load the staged set from the committed global store (on section open + Discard).
    private void HydrateEmotes()
    {
        EmoteSet snap = Store.Snapshot();
        _stagedEmotes = snap.Emotes.Select(e => new EmoteDraft
        {
            Shortcode = e.Shortcode,
            Emoji = e.Emoji,
            ImageSourcePath = string.IsNullOrEmpty(e.Image) ? null : Path.Combine(Store.Dir, e.Image),
            DisplayName = e.DisplayName,
        }).ToList();
        _hiddenDefaults = new HashSet<string>(snap.HiddenDefaults, StringComparer.OrdinalIgnoreCase);
        ClearEmoteEditor();
        RefreshEmotes();
    }

    private void ClearEmoteEditor()
    {
        _editingDraftId = null;
        _pendingImagePath = null;
        PendingImagePreview = null;
        NewEmoteShortcode = "";
        NewEmoteEmoji = "";
    }

    // Commit the staged library to the global store — called from Apply().
    private void CommitEmotes() => Store.Commit(_stagedEmotes, _hiddenDefaults.ToList());

    partial void OnEmoteFilterChanged(string value) => RefreshEmotes();

    // Rebuild the row list: undefined imports (red) first, then staged custom, then the
    // built-in defaults (active or hidden), filtered + alphabetical within each group.
    private void RefreshEmotes()
    {
        var rows = new List<EmoteRowViewModel>();
        var builtin = Game.Emotes.EmoteCatalog.BuiltIn.Shortcodes;
        var stagedDefined = _stagedEmotes.Where(d => !string.IsNullOrEmpty(d.Shortcode))
            .GroupBy(d => d.Shortcode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        foreach (EmoteDraft d in _stagedEmotes.Where(d => string.IsNullOrEmpty(d.Shortcode)))
            rows.Add(new EmoteRowViewModel("", isImage: true, "", Load(d.ImageSourcePath),
                "Imported — needs a shortcode", "Remove", isRed: true, draftId: d.Id));

        foreach ((string name, EmoteDraft d) in stagedDefined)
        {
            bool img = d.ImageSourcePath is not null;
            string source = builtin.ContainsKey(name) ? "Custom (overrides default)" : "Custom";
            rows.Add(new EmoteRowViewModel(name, img, img ? "" : d.Emoji ?? "", img ? Load(d.ImageSourcePath) : null,
                source, "Remove", draftId: d.Id));
        }

        foreach ((string name, Game.Emotes.Emote e) in builtin)
        {
            if (stagedDefined.ContainsKey(name)) continue;   // overridden by a custom
            bool hidden = _hiddenDefaults.Contains(name);
            bool img = e.Kind == Game.Emotes.EmoteKind.Image;
            rows.Add(new EmoteRowViewModel(name, img, img ? "" : e.Payload, img ? Load(e.Payload) : null,
                hidden ? "Hidden (default)" : "Default", hidden ? "Restore" : "Remove"));
        }

        string filter = EmoteFilter.Trim();
        IEnumerable<EmoteRowViewModel> filtered = filter.Length == 0
            ? rows
            : rows.Where(r => r.Shortcode.Contains(filter, StringComparison.OrdinalIgnoreCase));

        UserEmotes.Clear();
        foreach (EmoteRowViewModel r in filtered)
            UserEmotes.Add(r);
    }

    // Click a row → load it into the editor to change it. A staged / imported row keeps
    // its DraftId so "Add to emoji list" updates that same entry; a built-in default has
    // none, so editing it creates a custom override.
    partial void OnSelectedEmoteRowChanged(EmoteRowViewModel? value)
    {
        if (value is null) return;
        _pendingImagePath = null;
        PendingImagePreview = null;

        if (value.DraftId is { } id && _stagedEmotes.FirstOrDefault(d => d.Id == id) is { } d)
        {
            _editingDraftId = d.Id;
            NewEmoteShortcode = string.IsNullOrEmpty(d.Shortcode) ? d.SuggestedShortcode ?? "" : d.Shortcode;
            if (d.ImageSourcePath is { } p) { _pendingImagePath = p; PendingImagePreview = Load(p); NewEmoteEmoji = ""; }
            else NewEmoteEmoji = d.Emoji ?? "";
        }
        else
        {
            _editingDraftId = null;
            NewEmoteShortcode = value.Shortcode;
            NewEmoteEmoji = value.IsText ? value.PreviewText : "";   // an image default: pick a new image to override
        }
        EmoteStatus = "Editing — set an emoji or select an image, then Add to emoji list.";
    }

    // Pick an image for the emote being edited (staged, applied on Apply).
    [RelayCommand]
    private async Task SelectImageAsync()
    {
        if (HostWindow is not { } host) return;
        IReadOnlyList<IStorageFile> picked = await host.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select emote image",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.gif", "*.jpg", "*.jpeg", "*.webp" } },
                FilePickerFileTypes.All,
            },
        });
        if (picked.Count == 0) return;
        _pendingImagePath = picked[0].Path.LocalPath;
        PendingImagePreview = Load(_pendingImagePath);
        NewEmoteEmoji = "";
        EmoteStatus = "Image selected — set a shortcode and Add to emoji list.";
    }

    // Commit the editor (shortcode + emoji or selected image) into the staged list.
    [RelayCommand]
    private void AddToEmojiList()
    {
        if (EmoteStore.NormalizeShortcode(NewEmoteShortcode) is not { } name)
        { EmoteStatus = "Enter a shortcode using letters, digits, _ + or -."; return; }
        bool hasImage = _pendingImagePath is not null;
        bool hasEmoji = !string.IsNullOrWhiteSpace(NewEmoteEmoji);
        if (!hasImage && !hasEmoji) { EmoteStatus = "Paste an emoji or select an image first."; return; }

        EmoteDraft? target = _editingDraftId is { } id ? _stagedEmotes.FirstOrDefault(d => d.Id == id) : null;
        target ??= _stagedEmotes.FirstOrDefault(d => string.Equals(d.Shortcode, name, StringComparison.OrdinalIgnoreCase));
        if (target is null) { target = new EmoteDraft(); _stagedEmotes.Add(target); }

        target.Shortcode = name;
        target.SuggestedShortcode = null;
        if (hasImage) { target.ImageSourcePath = _pendingImagePath; target.Emoji = null; }
        else { target.Emoji = NewEmoteEmoji.Trim(); target.ImageSourcePath = null; }
        _hiddenDefaults.Remove(name);   // defining a name un-hides any default of that name

        MarkDirty();
        ClearEmoteEditor();
        EmoteStatus = $"Added :{name}: — Apply to save.";
        RefreshEmotes();
    }

    // Remove an active emote (delete a custom, or hide a default) / restore a hidden one.
    [RelayCommand]
    private void RemoveEmote(EmoteRowViewModel? row)
    {
        if (row is null) return;
        if (row.ActionLabel == "Restore")
            _hiddenDefaults.Remove(row.Shortcode);
        else if (row.DraftId is { } id && _stagedEmotes.FirstOrDefault(d => d.Id == id) is { } d)
            _stagedEmotes.Remove(d);
        else
            _hiddenDefaults.Add(row.Shortcode);

        MarkDirty();
        ClearEmoteEditor();
        RefreshEmotes();
    }

    [RelayCommand]
    private async Task ExportEmotesAsync()
    {
        if (HostWindow is not { } host) return;
        if (Store.Emotes.Count == 0) { EmoteStatus = "Nothing to export yet — add emotes and Apply first."; return; }
        IStorageFile? file = await host.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export emote pack",
            SuggestedFileName = "emotes.mudpack",
            DefaultExtension = "mudpack",
            FileTypeChoices = new[] { new FilePickerFileType("MudPlay emote pack") { Patterns = new[] { "*.mudpack", "*.zip" } } },
        });
        if (file is null) return;
        EmoteStatus = Store.Export(file.Path.LocalPath)
            ? $"Exported {Store.Emotes.Count} emote(s) (the last applied set)."
            : "Export failed.";
    }

    // Import a .mudpack / zip (defined emotes, plus any loose images as undefined rows).
    [RelayCommand]
    private async Task ImportPackAsync()
    {
        if (HostWindow is not { } host) return;
        IReadOnlyList<IStorageFile> picked = await host.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import emote pack or zip",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Emote pack / zip") { Patterns = new[] { "*.mudpack", "*.zip" } },
                FilePickerFileTypes.All,
            },
        });
        if (picked.Count == 0) return;
        IReadOnlyList<EmoteDraft>? drafts = Store.ReadPackageDrafts(picked[0].Path.LocalPath, EmoteTempDir);
        if (drafts is null) { EmoteStatus = "That file isn't a valid emote pack or zip."; return; }
        StageImported(drafts);
    }

    // Import a folder of images — each becomes an undefined (red) row to name.
    [RelayCommand]
    private async Task ImportFolderAsync()
    {
        if (HostWindow is not { } host) return;
        IReadOnlyList<IStorageFolder> folders = await host.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Import a folder of emote images",
            AllowMultiple = false,
        });
        if (folders.Count == 0) return;
        StageImported(Store.ReadFolderDrafts(folders[0].Path.LocalPath, EmoteTempDir));
    }

    private void StageImported(IReadOnlyList<EmoteDraft> drafts)
    {
        int defined = 0, undefined = 0;
        foreach (EmoteDraft d in drafts)
        {
            if (!string.IsNullOrEmpty(d.Shortcode))
            {
                if (_stagedEmotes.FirstOrDefault(s => string.Equals(s.Shortcode, d.Shortcode, StringComparison.OrdinalIgnoreCase)) is { } existing)
                    _stagedEmotes.Remove(existing);
                _hiddenDefaults.Remove(d.Shortcode);
                defined++;
            }
            else undefined++;
            _stagedEmotes.Add(d);
        }
        MarkDirty();
        RefreshEmotes();
        EmoteStatus = undefined > 0
            ? $"Imported {defined + undefined}; {undefined} need a shortcode (red) — click each to name it, then Apply."
            : $"Imported {defined} emote(s) — Apply to save.";
    }

    private static IReadOnlyList<FontFamilyOption> BuildConvoFontOptions() => FontFamilyOption.TextFaces(DefaultConvoFontUri);

    public TalkSectionViewModel() : this(AppServices.Current.Profile) { }

    public TalkSectionViewModel(ProfileService profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
        _profile.ProfileLoaded += OnProfileChanged;
        _profile.ProfileClosed += OnProfileClosedExternally;
        OnDispose(() =>
        {
            _profile.ProfileLoaded -= OnProfileChanged;
            _profile.ProfileClosed -= OnProfileClosedExternally;
        });
        _suppressDirty = true;
        LoadFromProfile();
        _suppressDirty = false;
    }

    public override void Apply()
    {
        if (_profile.Current is not { } profile) return;

        // Read the current section fresh so fields this tab doesn't expose — the
        // Conversation window's per-channel filter + auto-scroll toggles — carry
        // through untouched even if the user changed them while this tab was open.
        TalkSettings existing = ReadOrDefault();

        TalkSettings dto = new()
        {
            DisallowAllRemoteCommands        = DisallowAllRemoteCommands,
            DisallowPartyCommands            = DisallowPartyCommands,
            DisallowRemoteFromTelepaths      = DisallowRemoteFromTelepaths,
            DisallowRemoteFromGangpaths      = DisallowRemoteFromGangpaths,
            DisallowRemoteFromLocal          = DisallowRemoteFromLocal,
            DisallowRemoteFromBroadcast      = DisallowRemoteFromBroadcast,
            WarnOnInvalidRemoteCommand       = WarnOnInvalidRemoteCommand,
            RemoteCommandFailureMessage      = RemoteCommandFailureMessage ?? string.Empty,
            GreetPlayersWhenFirstMet         = GreetPlayersWhenFirstMet,
            LookBackWhenLookedAt             = LookBackWhenLookedAt,
            LookAtPlayersOnArrival           = LookAtPlayersOnArrival,
            RoostCheckByTelepath = RoostCheckByTelepath,
            QuestCheckByTelepath = QuestCheckByTelepath,
            LevelCheckByTelepath = LevelCheckByTelepath,
            WealthCheckByTelepath = WealthCheckByTelepath,
            ItemsCheckByTelepath = ItemsCheckByTelepath,
            LogConversations                 = LogConversations,
            LogTransactions                  = LogTransactions,
            LogMaxLines                      = LogMaxLines,
            // Store "" / 0 for the default so the delta stays clean and tracks
            // the app default if it ever moves.
            ConvoFont = SelectedConvoFont is { } cf && cf.Uri != DefaultConvoFontUri ? cf.Uri : "",
            ConvoFontSize = SelectedConvoFontSize is { } cs && cs.Value != DefaultConvoFontSize ? cs.Value : 0,
            // Set on the Display tab; kept as saved.
            ChannelColors = existing.ChannelColors,
            ConvoShowGossip     = existing.ConvoShowGossip,
            ConvoShowLocal      = existing.ConvoShowLocal,
            ConvoShowTelepath   = existing.ConvoShowTelepath,
            ConvoShowGangpath   = existing.ConvoShowGangpath,
            ConvoShowBroadcast  = existing.ConvoShowBroadcast,
            ConvoShowYell       = existing.ConvoShowYell,
            ConvoShowRealmEvent = existing.ConvoShowRealmEvent,
            ConvoAutoScroll     = existing.ConvoAutoScroll,
            ConvoShowEmotes     = ConvoShowEmotes,
        };

        profile.Settings ??= new();
        profile.Settings[TabKey] = SettingsSection.ToElement(dto);
        _profile.Save();

        ApplyToServices(dto);
        // Commit the staged emote library to the global store (writes disk + republishes
        // to the conversation window). Emotes are global, so this is separate from the
        // per-character Talk DTO above.
        CommitEmotes();
        ClearDirty();
    }

    public override void Discard()
    {
        _suppressDirty = true;
        LoadFromProfile();
        _suppressDirty = false;
        HydrateEmotes();   // drop staged emote edits, reload the committed set
        ClearDirty();
    }

    private void OnProfileChanged(CharacterProfile _) => ReloadAfterProfileSwap();
    private void OnProfileClosedExternally() => ReloadAfterProfileSwap();

    private void ReloadAfterProfileSwap()
    {
        _suppressDirty = true;
        LoadFromProfile();
        _suppressDirty = false;
        ClearDirty();
        OnPropertyChanged(nameof(HasProfile));
    }

    private void LoadFromProfile()
    {
        TalkSettings dto = ReadOrDefault();
        DisallowAllRemoteCommands       = dto.DisallowAllRemoteCommands;
        DisallowPartyCommands           = dto.DisallowPartyCommands;
        DisallowRemoteFromTelepaths     = dto.DisallowRemoteFromTelepaths;
        DisallowRemoteFromGangpaths     = dto.DisallowRemoteFromGangpaths;
        DisallowRemoteFromLocal         = dto.DisallowRemoteFromLocal;
        DisallowRemoteFromBroadcast     = dto.DisallowRemoteFromBroadcast;
        WarnOnInvalidRemoteCommand      = dto.WarnOnInvalidRemoteCommand;
        RemoteCommandFailureMessage     = dto.RemoteCommandFailureMessage;
        GreetPlayersWhenFirstMet        = dto.GreetPlayersWhenFirstMet;
        LookBackWhenLookedAt            = dto.LookBackWhenLookedAt;
        LookAtPlayersOnArrival          = dto.LookAtPlayersOnArrival;
        RoostCheckByTelepath = dto.RoostCheckByTelepath;
        QuestCheckByTelepath = dto.QuestCheckByTelepath;
        LevelCheckByTelepath = dto.LevelCheckByTelepath;
        WealthCheckByTelepath = dto.WealthCheckByTelepath;
        ItemsCheckByTelepath = dto.ItemsCheckByTelepath;
        LogConversations                = dto.LogConversations;
        LogTransactions                 = dto.LogTransactions;
        LogMaxLines                     = dto.LogMaxLines;
        SelectedConvoFont = ConvoFontOptions.FirstOrDefault(o => o.Uri == dto.ConvoFont)
                            ?? ConvoFontOptions[0];
        SelectedConvoFontSize = ConvoFontSizeOptions.FirstOrDefault(o => o.Value == dto.ConvoFontSize)
                                ?? ConvoFontSizeOptions.First(o => o.Value == DefaultConvoFontSize);
        ConvoShowEmotes = dto.ConvoShowEmotes;
        HydrateEmotes();

        // Mirror loaded settings into the live engine so the user's
        // policy applies from first connection, not just after the
        // Settings window is visited.
        ApplyToServices(dto);
    }

    private TalkSettings ReadOrDefault() => SettingsSection.Read<TalkSettings>(_profile.Current, TabKey);

    private static void ApplyToServices(TalkSettings dto)
    {
        Game.Remote.RemoteCommandManager engine = AppServices.Current.RemoteCommands;
        engine.MasterDisable           = dto.DisallowAllRemoteCommands;
        engine.DisallowPartyDirectives = dto.DisallowPartyCommands;
        engine.DisableTelepathChannel  = dto.DisallowRemoteFromTelepaths;
        engine.DisableGangpathChannel  = dto.DisallowRemoteFromGangpaths;
        engine.DisableLocalChannel     = dto.DisallowRemoteFromLocal;
        engine.DisableBroadcastChannel = dto.DisallowRemoteFromBroadcast;
        engine.WarnOnDenial            = dto.WarnOnInvalidRemoteCommand;
        engine.FailureMessage          = dto.RemoteCommandFailureMessage ?? string.Empty;

        AppServices.Current.Greet.Enabled = dto.GreetPlayersWhenFirstMet;
        AppServices.Current.PlayerLook.LookBackWhenLookedAt   = dto.LookBackWhenLookedAt;
        AppServices.Current.PlayerLook.LookAtPlayersOnArrival = dto.LookAtPlayersOnArrival;
        AppServices.Current.PartyBroadcaster.ChecksByTelepath = AppServices.ChecksByTelepathFrom(dto);
        AppServices.Current.SessionLog.ApplySettings(dto);

        // Push the row font + channel colours into the live display channel; an open
        // Conversation window observes these and re-fonts / re-colours on the spot. A
        // plain profile Save fires neither ProfileLoaded nor ProfileMutated, so without
        // this the window would only pick the changes up on the next open.
        AppServices.Current.Display.ConvoFontFamily = dto.ConvoFont ?? "";
        AppServices.Current.Display.ConvoFontSize = dto.ConvoFontSize;
        AppServices.Current.Display.ConvoChannelColors = dto.ChannelColors;
        AppServices.Current.Display.ConvoShowEmotes = dto.ConvoShowEmotes;
    }

    // ----- IsDirty plumbing -----

    private void ClearDirty()
    {
        _dirty = false;
        OnPropertyChanged(nameof(IsDirty));
    }

    partial void OnDisallowAllRemoteCommandsChanged(bool value)       => MarkDirty();
    partial void OnDisallowPartyCommandsChanged(bool value)           => MarkDirty();
    partial void OnDisallowRemoteFromTelepathsChanged(bool value)     => MarkDirty();
    partial void OnDisallowRemoteFromGangpathsChanged(bool value)     => MarkDirty();
    partial void OnDisallowRemoteFromLocalChanged(bool value)         => MarkDirty();
    partial void OnDisallowRemoteFromBroadcastChanged(bool value)     => MarkDirty();
    partial void OnWarnOnInvalidRemoteCommandChanged(bool value)      => MarkDirty();
    partial void OnRemoteCommandFailureMessageChanged(string value)   => MarkDirty();
    partial void OnGreetPlayersWhenFirstMetChanged(bool value)        => MarkDirty();
    partial void OnLookBackWhenLookedAtChanged(bool value)            => MarkDirty();
    partial void OnLookAtPlayersOnArrivalChanged(bool value)          => MarkDirty();
    partial void OnRoostCheckByTelepathChanged(bool value) => MarkDirty();
    partial void OnQuestCheckByTelepathChanged(bool value) => MarkDirty();
    partial void OnLevelCheckByTelepathChanged(bool value) => MarkDirty();
    partial void OnWealthCheckByTelepathChanged(bool value) => MarkDirty();
    partial void OnItemsCheckByTelepathChanged(bool value) => MarkDirty();
    partial void OnLogConversationsChanged(bool value)                => MarkDirty();
    partial void OnLogTransactionsChanged(bool value)                 => MarkDirty();
    partial void OnLogMaxLinesChanged(int value)                      => MarkDirty();
    partial void OnSelectedConvoFontChanged(FontFamilyOption? value)  => MarkDirty();
    partial void OnSelectedConvoFontSizeChanged(FontSizeOption? value) => MarkDirty();
    partial void OnConvoShowEmotesChanged(bool value)                 => MarkDirty();

    private void MarkDirty()
    {
        if (_suppressDirty) return;
        if (_dirty) return;
        _dirty = true;
        OnPropertyChanged(nameof(IsDirty));
    }
}
