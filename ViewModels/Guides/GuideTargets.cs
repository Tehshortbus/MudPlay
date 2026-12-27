namespace MudPlay.ViewModels.Guides;

// The controls a guide line can ask the user to click. A control says which one
// it is with Controls.GuideHighlight.Key, in XAML or where code builds it, and is
// ringed while the guide's current step waits on it. A test checks every target a
// guide names is declared here and tagged on some control.
public static class GuideTargets
{
    // A row of a list that shows one row per section or set takes its key from the
    // row: the prefix then the row's id (XAML builds it with StringFormat).
    public const string SettingsSectionPrefix = "SettingsSection.";
    public const string WorkshopTabPrefix = "WorkshopTab.";
    public const string GearSetPrefix = "GearSet.";

    public static string SettingsSection(string id) => SettingsSectionPrefix + id;
    public static string WorkshopTab(string id) => WorkshopTabPrefix + id;
    public static string GearSet(Models.Profile.EquipTriggerType trigger) => GearSetPrefix + trigger;

    // ----- Main window menus ---------------------------------------------
    public const string ProfileManagementMenu = "ProfileManagementMenu";
    public const string ConnectMenu = "ConnectMenu";
    public const string ImportMdbMenu = "ImportMdbMenu";
    public const string ImportMpMenu = "ImportMpMenu";
    public const string OpenBrowserMenu = "OpenBrowserMenu";
    public const string SettingsMenu = "SettingsMenu";
    public const string NavigationMenu = "NavigationMenu";
    public const string WorkshopMenu = "WorkshopMenu";
    public const string MonsterIntelMenu = "MonsterIntelMenu";
    public const string BuffWatchdogMenu = "BuffWatchdogMenu";
    public const string PartyHealingMenu = "PartyHealingMenu";
    public const string PlayersMenu = "PlayersMenu";
    public const string MacrosMenu = "MacrosMenu";
    public const string TriggersMenu = "TriggersMenu";
    public const string AliasesMenu = "AliasesMenu";
    public const string EventsMenu = "EventsMenu";
    public const string EquipMenu = "EquipMenu";
    public const string CombatProfilesMenu = "CombatProfilesMenu";
    public const string AutoSneakMenu = "AutoSneakMenu";
    public const string BugReportMenu = "BugReportMenu";
    public const string ReportIssueMenu = "ReportIssueMenu";

    // ----- Profile Management + Settings ----------------------------------
    public const string AddBbsButton = "AddBbsButton";
    public const string AddCharacterButton = "AddCharacterButton";
    public const string NameSaveButton = "NameSaveButton";
    public const string BbsHostPort = "BbsHostPort";
    public const string SettingsSectionList = "SettingsSectionList";
    public const string SettingsSearchBox = "SettingsSearchBox";
    public const string SettingsApplyButton = "SettingsApplyButton";
    public const string SettingsOkButton = "SettingsOkButton";
    public const string CombatProfileAddButton = "CombatProfileAddButton";
    public const string CombatProfileNameBox = "CombatProfileNameBox";
    public const string DoBackstabBox = "DoBackstabBox";
    public const string RunIfBsFailsBox = "RunIfBsFailsBox";
    public const string EventNewButton = "EventNewButton";
    public const string EventWhenSection = "EventWhenSection";
    public const string EventDoSection = "EventDoSection";
    public const string EventSaveButton = "EventSaveButton";

    // ----- Navigation ------------------------------------------------------
    public const string NavSearchBox = "NavSearchBox";
    public const string NavMap = "NavMap";
    public const string NavAvoidRooms = "NavAvoidRooms";
    public const string NavAvoidRoomsButton = "NavAvoidRoomsButton";
    public const string NavSimulatorButton = "NavSimulatorButton";
    public const string NavEstimateButton = "NavEstimateButton";
    public const string NavEstimateSettingsButton = "NavEstimateSettingsButton";
    public const string NavEstimatorPanel = "NavEstimatorPanel";
    public const string NavManagementButton = "NavManagementButton";
    public const string SessionStatsMenu = "SessionStatsMenu";
    public const string RoundTotalsMenu = "RoundTotalsMenu";
    public const string ProgramLogMenu = "ProgramLogMenu";
    public const string WireInspectorMenu = "WireInspectorMenu";
    public const string NavAvoidSetsButton = "NavAvoidSetsButton";
    public const string AvoidEditorAddButton = "AvoidEditorAddButton";
    public const string AvoidEditorSaveButton = "AvoidEditorSaveButton";
    public const string AvoidSetNewButton = "AvoidSetNewButton";
    public const string AvoidSetAddButton = "AvoidSetAddButton";
    public const string AvoidSetPickOnMapBox = "AvoidSetPickOnMapBox";
    public const string AvoidSetNameBox = "AvoidSetNameBox";
    public const string AvoidSetSaveButton = "AvoidSetSaveButton";
    public const string LoopModeChip = "LoopModeChip";
    public const string LairModeChip = "LairModeChip";
    public const string SaveChip = "SaveChip";
    public const string GoChip = "GoChip";
    public const string LoopGoButton = "LoopGoButton";
    public const string LairSetupGoButton = "LairSetupGoButton";
    public const string LoopRoomList = "LoopRoomList";
    public const string LoopSettingsButton = "LoopSettingsButton";
    public const string LoopNameBox = "LoopNameBox";
    public const string LoopSaveButton = "LoopSaveButton";
    public const string LairNameBox = "LairNameBox";
    public const string LairFavoriteBox = "LairFavoriteBox";
    public const string LairSaveButton = "LairSaveButton";
    public const string WaypointCommandBox = "WaypointCommandBox";
    public const string WaypointDelay = "WaypointDelay";
    public const string WaypointSaveButton = "WaypointSaveButton";
    public const string MpLoopNameBox = "MpLoopNameBox";
    public const string MpSetRoomBox = "MpSetRoomBox";
    public const string MpVerifyButton = "MpVerifyButton";
    public const string MpAcceptButton = "MpAcceptButton";

    // ----- Game Data Browser and its editors ------------------------------
    public const string GameDataSearchBox = "GameDataSearchBox";
    public const string GameDataTableList = "GameDataTableList";
    public const string GameDataFilterBox = "GameDataFilterBox";
    public const string GameDataColumnsButton = "GameDataColumnsButton";
    public const string GameDataAddButton = "GameDataAddButton";
    public const string GameDataRemoveButton = "GameDataRemoveButton";
    public const string GameDataRows = "GameDataRows";
    public const string BatchEditButton = "BatchEditButton";
    public const string MacroCaptureButton = "MacroCaptureButton";
    public const string MacroCommandBox = "MacroCommandBox";
    public const string MacroSaveButton = "MacroSaveButton";
    public const string AliasNameBox = "AliasNameBox";
    public const string AliasExpansionBox = "AliasExpansionBox";
    public const string AliasSaveButton = "AliasSaveButton";
    public const string TriggerNameBox = "TriggerNameBox";
    public const string TriggerEnabledBox = "TriggerEnabledBox";
    public const string TriggerScopeBox = "TriggerScopeBox";
    public const string TriggerMatchTypeBox = "TriggerMatchTypeBox";
    public const string TriggerPatternBox = "TriggerPatternBox";
    public const string TriggerResponseBox = "TriggerResponseBox";
    public const string TriggerSaveButton = "TriggerSaveButton";
    public const string PlayerPermissionBoxes = "PlayerPermissionBoxes";
    public const string PlayerAllButton = "PlayerAllButton";
    public const string PlayerSaveButton = "PlayerSaveButton";

    // ----- Character windows ------------------------------------------------
    public const string MonsterFilterBox = "MonsterFilterBox";
    public const string MonsterGrid = "MonsterGrid";
    public const string ItemFinderResetButton = "ItemFinderResetButton";
    public const string ItemFinderNameBox = "ItemFinderNameBox";
    public const string GearFinderButton = "GearFinderButton";
    public const string GearFinderAddButton = "GearFinderAddButton";
    public const string FindBestButton = "FindBestButton";
    public const string EnableSetButton = "EnableSetButton";
    public const string UpdateFromLiveButton = "UpdateFromLiveButton";
    public const string SlotItemBox = "SlotItemBox";
    public const string EquipNowButton = "EquipNowButton";
    public const string ReadSpellListButton = "ReadSpellListButton";
    public const string AddBuffButton = "AddBuffButton";
    public const string AddAllBlessesButton = "AddAllBlessesButton";
    public const string AddBuffOkButton = "AddBuffOkButton";
    // ----- Party & Healing window ------------------------------------------
    public const string PartyHealingTabs = "PartyHealingTabs";
    public const string PartyFrames = "PartyFrames";
    public const string PartyHealChips = "PartyHealChips";
    public const string PartyFrameMenuButton = "PartyFrameMenuButton";
    public const string PartySimulateButton = "PartySimulateButton";
    public const string HealingProfileChips = "HealingProfileChips";
    public const string SelfHealingSection = "SelfHealingSection";
    public const string MinorHealBox = "MinorHealBox";
    public const string SelfHotRows = "SelfHotRows";
    public const string MinorHotBox = "MinorHotBox";
    public const string MinorHotCooldownBox = "MinorHotCooldownBox";
    public const string PartyHealingSection = "PartyHealingSection";
    public const string PartyHotRows = "PartyHotRows";
    public const string FrameClickSection = "FrameClickSection";
    public const string LeftClickBox = "LeftClickBox";
    public const string CuresSection = "CuresSection";

    public const string BugReportDescription = "BugReportDescription";
    public const string BugReportWriteButton = "BugReportWriteButton";

    // ----- Player Workshop pages -------------------------------------------
    public const string QuestAutoRunButton = "QuestAutoRunButton";
    public const string QuestRunStartButton = "QuestRunStartButton";
    public const string TaskAutoRunButton = "TaskAutoRunButton";
    public const string SyncTimersButton = "SyncTimersButton";
    public const string ManageBossesButton = "ManageBossesButton";
    public const string BossMarkButton = "BossMarkButton";
    public const string BossNowButton = "BossNowButton";
    public const string AutoRecoverBox = "AutoRecoverBox";
    public const string RecoverNowButton = "RecoverNowButton";
    public const string SellTourButton = "SellTourButton";
    public const string RoombaStartSweepButton = "RoombaStartSweepButton";
    public const string RoombaAddRoomButton = "RoombaAddRoomButton";
    public const string AddLevelButton = "AddLevelButton";
    public const string TrainNowButton = "TrainNowButton";
    public const string AutoTrainBox = "AutoTrainBox";

    // ----- Settings pages ----------------------------------------------------
    public const string AutoHealBox = "AutoHealBox";
    public const string AutoRestBox = "AutoRestBox";
    public const string AutoLightBox = "AutoLightBox";
    public const string AutoGetItemsBox = "AutoGetItemsBox";
    public const string AutoGetCashBox = "AutoGetCashBox";
    public const string PreferredLightBox = "PreferredLightBox";
    public const string BankBox = "BankBox";
    public const string PvpEnabledBox = "PvpEnabledBox";
}
