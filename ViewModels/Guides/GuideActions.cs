namespace MudPlay.ViewModels.Guides;

// The actions a guide line can tick on. Each is reported — through
// AppServices.NotifyTourAction, or straight to MainWindowViewModel.Guide — from the
// point where the user really does the thing, so a line ticks however the user got
// there (menu, hotkey, toolbar, right-click). A test checks every key a guide uses
// is declared here and raised somewhere in the code.
public static class GuideActions
{
    // Report an action from any window. A no-op until MainWindow wires the bridge.
    public static void Report(string key) => Services.AppServices.CurrentOrNull?.NotifyTourAction?.Invoke(key);

    // ----- First-time setup ----------------------------------------------
    public const string ProfileManagement = "ProfileManagement";
    public const string AddBbs = "AddBbs";
    public const string BbsHostPort = "BbsHostPort";
    public const string BbsSaved = "BbsSaved";
    public const string AddCharacter = "AddCharacter";
    public const string CharacterAdded = "CharacterAdded";
    public const string ImportMdb = "ImportMdb";
    public const string GameDataImported = "GameDataImported";

    // ----- Navigation -----------------------------------------------------
    public const string NavigationOpened = "NavigationOpened";
    public const string LoopHasTwoRooms = "LoopHasTwoRooms";
    public const string LoopSaved = "LoopSaved";
    public const string LoopStarted = "LoopStarted";
    public const string TwoLairsMarked = "TwoLairsMarked";
    public const string LairSetupSaved = "LairSetupSaved";
    public const string AutoLairStarted = "AutoLairStarted";
    public const string DestinationQueued = "DestinationQueued";
    public const string WalkStarted = "WalkStarted";
    public const string WaypointActionSaved = "WaypointActionSaved";
    public const string MpImportStarted = "MpImportStarted";
    public const string MpImportAccepted = "MpImportAccepted";

    // ----- Automation -----------------------------------------------------
    public const string MacrosShown = "MacrosShown";
    public const string MacroAdded = "MacroAdded";
    public const string AliasesShown = "AliasesShown";
    public const string AliasAdded = "AliasAdded";
    public const string TriggersShown = "TriggersShown";
    public const string TriggerAdded = "TriggerAdded";
    public const string EventsShown = "EventsShown";
    public const string EventAdded = "EventAdded";

    // ----- Character + game data -----------------------------------------
    public const string MonsterIntelOpened = "MonsterIntelOpened";
    public const string MonsterFiltered = "MonsterFiltered";
    public const string MonsterSelected = "MonsterSelected";
    public const string WorkshopOpened = "WorkshopOpened";
    public const string ItemFinderShown = "ItemFinderShown";
    public const string GearFinderRun = "GearFinderRun";
    public const string EquipmentManagerShown = "EquipmentManagerShown";
    public const string GearSetEdited = "GearSetEdited";
    public const string DefaultSetPicked = "DefaultSetPicked";
    public const string DefaultSetEdited = "DefaultSetEdited";
    public const string BackstabSetPicked = "BackstabSetPicked";
    public const string BackstabSetEdited = "BackstabSetEdited";
    public const string BackstabSetEnabled = "BackstabSetEnabled";
    public const string BackstabTurnedOn = "BackstabTurnedOn";
    public const string GameDataBrowserOpened = "GameDataBrowserOpened";
    public const string BrowserSectionPicked = "BrowserSectionPicked";
    public const string BrowserFiltered = "BrowserFiltered";
    public const string PlayersShown = "PlayersShown";
    public const string PlayerPermissionsSaved = "PlayerPermissionsSaved";
    public const string BuffWatchdogOpened = "BuffWatchdogOpened";
    public const string PartyHealingOpened = "PartyHealingOpened";
    public const string PartyHealingTabShown = "PartyHealingTabShown";
    public const string PartyHealingEdited = "PartyHealingEdited";
    public const string BuffAdded = "BuffAdded";
    public const string CpAllocationShown = "CpAllocationShown";
    public const string QuestStatusShown = "QuestStatusShown";
    public const string QuestPreviewed = "QuestPreviewed";
    public const string QuestRunStarted = "QuestRunStarted";
    public const string TaskRunStarted = "TaskRunStarted";
    public const string BossesShown = "BossesShown";
    public const string BossTimerMarked = "BossTimerMarked";
    public const string DeathRecoveryShown = "DeathRecoveryShown";
    public const string ChestOffloadShown = "ChestOffloadShown";
    public const string RoombaShown = "RoombaShown";
    public const string RoombaRoomMarked = "RoombaRoomMarked";
    public const string RoomAvoided = "RoomAvoided";
    public const string RoomUnavoided = "RoomUnavoided";
    public const string AvoidSetToggled = "AvoidSetToggled";
    public const string AvoidRoomsEditorShown = "AvoidRoomsEditorShown";
    public const string AvoidRoomsSaved = "AvoidRoomsSaved";
    public const string AvoidSetEditorShown = "AvoidSetEditorShown";
    public const string AvoidSetRoomAdded = "AvoidSetRoomAdded";
    public const string AvoidSetSaved = "AvoidSetSaved";
    public const string DisplaySectionShown = "DisplaySectionShown";
    public const string StatlineSectionShown = "StatlineSectionShown";
    public const string TalkSectionShown = "TalkSectionShown";
    public const string ToolbarSectionShown = "ToolbarSectionShown";
    public const string OtherSectionShown = "OtherSectionShown";
    public const string CharacterInfoShown = "CharacterInfoShown";
    public const string LevelProjectionShown = "LevelProjectionShown";
    public const string RealmRankingsShown = "RealmRankingsShown";
    public const string SessionStatsOpened = "SessionStatsOpened";
    public const string RoundTotalsOpened = "RoundTotalsOpened";
    public const string ProgramLogOpened = "ProgramLogOpened";
    public const string WireInspectorOpened = "WireInspectorOpened";
    public const string SimulatorOpened = "SimulatorOpened";
    public const string NavigationManagementOpened = "NavigationManagementOpened";
    public const string EstimatorStarted = "EstimatorStarted";
    public const string EstimatorHasTwoRooms = "EstimatorHasTwoRooms";
    public const string StashRoomMarked = "StashRoomMarked";
    public const string StashRoomCleared = "StashRoomCleared";

    // ----- Settings + diagnostics ----------------------------------------
    public const string SettingsOpened = "SettingsOpened";
    public const string SettingsSearched = "SettingsSearched";
    public const string SettingsSectionPicked = "SettingsSectionPicked";
    public const string SettingsApplied = "SettingsApplied";
    public const string CombatSectionShown = "CombatSectionShown";
    public const string AutoLightSectionShown = "AutoLightSectionShown";
    public const string AutoTrainerSectionShown = "AutoTrainerSectionShown";
    public const string HealthSectionShown = "HealthSectionShown";
    public const string HealingSectionShown = "HealingSectionShown";
    public const string CashSectionShown = "CashSectionShown";
    public const string PartySectionShown = "PartySectionShown";
    public const string TeleportsSectionShown = "TeleportsSectionShown";
    public const string SpellsSectionShown = "SpellsSectionShown";
    public const string RoomSpellsSectionShown = "RoomSpellsSectionShown";
    public const string SoundsSectionShown = "SoundsSectionShown";
    public const string PvpSectionShown = "PvpSectionShown";
    public const string BugReportWritten = "BugReportWritten";
}
