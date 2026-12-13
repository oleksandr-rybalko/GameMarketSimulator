namespace GameMarketSim.Editor
{
    /// <summary>
    /// Central list of project asset paths used by the editor setup tools.
    /// </summary>
    internal static class EditorPaths
    {
        public const string ProjectRoot = "Assets/_Project";

        public const string ArtRoot = ProjectRoot + "/Art";
        public const string GeneratedPlaceholders = ArtRoot + "/GeneratedPlaceholders";
        public const string AudioRoot = ProjectRoot + "/Audio";

        public const string DataRoot = ProjectRoot + "/Data";
        public const string DataMilestones = DataRoot + "/Milestones";
        public const string DataOffers = DataRoot + "/Offers";
        public const string DataDecorations = DataRoot + "/Decorations";
        public const string DataDialogues = DataRoot + "/Dialogues";
        public const string DataEmails = DataRoot + "/Emails";

        public const string GameBalanceConfig = DataRoot + "/GameBalanceConfig.asset";
        public const string GameDatabase = DataRoot + "/GameDatabase.asset";

        public const string ScenesFolder = ProjectRoot + "/Scenes";
        public const string MainGameScene = ScenesFolder + "/MainGame.unity";

        public const string ScriptsRoot = ProjectRoot + "/Scripts";

        public const string UiRoot = ProjectRoot + "/UI";
        public const string UiDocuments = UiRoot + "/Documents";
        public const string UiStyles = UiRoot + "/Styles";
        public const string UiThemes = UiRoot + "/Themes";
        public const string UiPanelSettingsFolder = UiRoot + "/PanelSettings";

        public const string RuntimeTheme = UiThemes + "/GameRuntimeTheme.tss";
        public const string GamePanelSettings = UiPanelSettingsFolder + "/GamePanelSettings.asset";
        public const string DebugOverlayUxml = UiDocuments + "/DebugOverlay.uxml";
        public const string OfficeViewUxml = UiDocuments + "/OfficeView.uxml";
        public const string OfferCardTemplateUxml = UiDocuments + "/OfferCardTemplate.uxml";
        public const string OwnedGameCardTemplateUxml = UiDocuments + "/OwnedGameCardTemplate.uxml";
        public const string DailyReportViewUxml = UiDocuments + "/DailyReportView.uxml";
        public const string DailyReportGameRowTemplateUxml = UiDocuments + "/DailyReportGameRowTemplate.uxml";
        public const string ApartmentViewUxml = UiDocuments + "/ApartmentView.uxml";
        public const string ChapterEndViewUxml = UiDocuments + "/ChapterEndView.uxml";
        public const string TransitionViewUxml = UiDocuments + "/TransitionView.uxml";
        public const string ConfirmModalUxml = UiDocuments + "/ConfirmModal.uxml";
        public const string ShellMenuViewUxml = UiDocuments + "/ShellMenuView.uxml";
        public const string CommonUss = UiStyles + "/Common.uss";
        public const string ThemeDarkOfficeUss = UiStyles + "/ThemeDarkOffice.uss";
        public const string DailyReportUss = UiStyles + "/DailyReport.uss";
        public const string ApartmentUss = UiStyles + "/Apartment.uss";
        public const string ChapterEndUss = UiStyles + "/ChapterEnd.uss";
        public const string TransitionUss = UiStyles + "/Transition.uss";
        public const string ConfirmModalUss = UiStyles + "/ConfirmModal.uss";
        public const string ShellMenuUss = UiStyles + "/ShellMenu.uss";

        public const string BgOffice = GeneratedPlaceholders + "/bg_office.png";
        public const string BgApartment = GeneratedPlaceholders + "/bg_apartment.png";
        public const string BgTransitionMorning = GeneratedPlaceholders + "/bg_transition_morning.png";
        public const string BgTransitionEvening = GeneratedPlaceholders + "/bg_transition_evening.png";
        public const string BgEveningCoffee = GeneratedPlaceholders + "/bg_evening_coffee.png";
        public const string BgEveningWork = GeneratedPlaceholders + "/bg_evening_work.png";
        public const string BgEveningRest = GeneratedPlaceholders + "/bg_evening_rest.png";

        public const string DecorCactus = GeneratedPlaceholders + "/decor_cactus.png";
        public const string DecorMug = GeneratedPlaceholders + "/decor_mug.png";
        public const string DecorFigurine = GeneratedPlaceholders + "/decor_figurine.png";
        public const string DecorJessicaMug = GeneratedPlaceholders + "/decor_jessica_mug.png";
        public const string DecorMotorcycle = GeneratedPlaceholders + "/decor_motorcycle.png";

        public const string AvatarJessica = GeneratedPlaceholders + "/avatar_jessica.png";
        public const string AvatarMarek = GeneratedPlaceholders + "/avatar_marek.png";
        public const string AvatarDorota = GeneratedPlaceholders + "/avatar_dorota.png";
        public const string PhotoPianka = GeneratedPlaceholders + "/photo_pianka.png";

        public const string CoverKociaKawiarnia = GeneratedPlaceholders + "/cover_kocia_kawiarnia.png";
        public const string CoverSzeptyPuszczy = GeneratedPlaceholders + "/cover_szepty_puszczy.png";
        public const string CoverKryptaZaru = GeneratedPlaceholders + "/cover_krypta_zaru.png";
        public const string CoverGildiaAlchemikow = GeneratedPlaceholders + "/cover_gildia_alchemikow.png";
        public const string CoverStacjaOrbita = GeneratedPlaceholders + "/cover_stacja_orbita.png";
        public const string CoverZelazneTory = GeneratedPlaceholders + "/cover_zelazne_tory.png";
        public const string CoverTurboDrift = GeneratedPlaceholders + "/cover_turbo_drift.png";
        public const string CoverNeonowiKurierzy = GeneratedPlaceholders + "/cover_neonowi_kurierzy.png";

        public const string AudioAmbientOffice = AudioRoot + "/ambient_office.wav";
        public const string AudioAmbientApartment = AudioRoot + "/ambient_apartment_night.wav";
        public const string AudioSfxClick = AudioRoot + "/sfx_ui_click.wav";
        public const string AudioSfxEmail = AudioRoot + "/sfx_email_notify.wav";
        public const string AudioSfxPhone = AudioRoot + "/sfx_phone_message.wav";
        public const string AudioSfxPayment = AudioRoot + "/sfx_payment.wav";
        public const string AudioSfxServerAlarm = AudioRoot + "/sfx_server_alarm.wav";
        public const string AudioSfxTransitionStamp = AudioRoot + "/sfx_transition_stamp.wav";
        public const string AudioSfxJessicaVoiceDefault = AudioRoot + "/sfx_jessica_voice_default.wav";

        public static readonly string[] RequiredFolders =
        {
            ProjectRoot,
            ArtRoot,
            GeneratedPlaceholders,
            AudioRoot,
            DataRoot,
            DataMilestones,
            DataOffers,
            DataDecorations,
            DataDialogues,
            DataEmails,
            ScenesFolder,
            ScriptsRoot,
            ScriptsRoot + "/Core",
            ScriptsRoot + "/Data",
            ScriptsRoot + "/Simulation",
            ScriptsRoot + "/World2D",
            ScriptsRoot + "/UI",
            ScriptsRoot + "/Editor",
            UiRoot,
            UiDocuments,
            UiStyles,
            UiThemes,
            UiPanelSettingsFolder
        };
    }
}
