using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.ModLoaders.FabricMC;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KOKI.Launcher;

public partial class MainWindow : Window
{
    private readonly string _dataDirectory;
    private readonly string _profilesFile;
    private readonly string _accountsFile;
    private readonly string _settingsFile;
    private readonly string _logFile;
    private readonly string _serversFile;
    private readonly List<LauncherProfile> _profiles;
    private readonly ObservableCollection<LauncherProfile> _profileCards = [];
    private readonly ObservableCollection<FavoriteServer> _favoriteServers = [];
    private readonly ObservableCollection<string> _versions = [];
    private readonly ObservableCollection<ModrinthProject> _modResults = [];
    private readonly ObservableCollection<InstalledModEntry> _installedMods = [];
    private static readonly HttpClient SkinHttpClient = new() { Timeout = TimeSpan.FromSeconds(20) };
    private LauncherSettings _settings = new();
    private JELoginHandler? _loginHandler;
    private MSession? _session;
    private LauncherProfile? _activeProfile;
    private bool _busy;
    private bool _loadingProfile;
    private bool _loadingAppearance;
    private MinecraftProfileSnapshot? _minecraftProfile;
    private int _maximumRamMb = 4096;
    private int _totalRamMb = 16384;

    public MainWindow()
    {
        InitializeComponent();

        _dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KOKI Launcher");
        _profilesFile = Path.Combine(_dataDirectory, "profiles.json");
        _accountsFile = Path.Combine(_dataDirectory, "accounts.json");
        _settingsFile = Path.Combine(_dataDirectory, "settings.json");
        _serversFile = Path.Combine(_dataDirectory, "servers.json");
        _logFile = Path.Combine(_dataDirectory, "logs", "native-launcher.log");

        Directory.CreateDirectory(_dataDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(_logFile)!);

        _settings = LauncherSettingsStore.Load(_settingsFile);
        ApplyAppearance(loadControls: true);

        _profiles = ProfileStore.Load(_profilesFile);
        foreach (var profile in _profiles)
            EnsureProfileDirectory(profile);

        ProfileCombo.ItemsSource = _profiles;
        ProfileCardsList.ItemsSource = _profileCards;
        HomeServersList.ItemsSource = _favoriteServers;
        ServersPageList.ItemsSource = _favoriteServers;
        VersionCombo.ItemsSource = _versions;
        ModsList.ItemsSource = _modResults;
        InstalledModsList.ItemsSource = _installedMods;

        foreach (var profile in _profiles)
            _profileCards.Add(profile);
        foreach (var server in LoadFavoriteServers())
            _favoriteServers.Add(server);

        UpdateSystemRecommendations();
        ProfileCombo.SelectedIndex = 0;
        RefreshServersStatus();

        WriteLog("KOKI Native launcher started.");
        RefreshLogPreview();

        Loaded += async (_, _) =>
        {
            RefreshSavedAccounts();
            await RefreshVersionsAsync();
        };
    }

    private string GetProfileGameDirectory(LauncherProfile profile)
    {
        return Path.Combine(_dataDirectory, "Profiles", profile.Id, "game");
    }

    private void EnsureProfileDirectory(LauncherProfile profile)
    {
        profile.GameDirectory = GetProfileGameDirectory(profile);
        Directory.CreateDirectory(profile.GameDirectory);
    }

    private void ApplyProfile(LauncherProfile profile)
    {
        _loadingProfile = true;
        _activeProfile = profile;
        EnsureProfileDirectory(profile);
        ProfilePathText.Text = profile.GameDirectory;
        VersionCombo.Text = profile.Version;
        _maximumRamMb = Math.Min(profile.RamMb, GetSafeRamMaximumMb());
        if (_maximumRamMb != profile.RamMb)
        {
            profile.RamMb = _maximumRamMb;
            WriteLog($"RAM allocation for {profile.Name} was capped to {_maximumRamMb / 1024d:0.#} GB for system safety.");
        }
        LoaderCombo.SelectedIndex = string.Equals(profile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        for (var i = 0; i < RamCombo.Items.Count; i++)
        {
            if (RamCombo.Items[i] is ComboBoxItem item &&
                int.TryParse(item.Tag?.ToString(), out var ram) &&
                ram == profile.RamMb)
            {
                RamCombo.SelectedIndex = i;
                break;
            }
        }

        _loadingProfile = false;
        SaveProfiles();
        if (_settings.RememberLastProfile)
            LauncherSettingsStore.Save(_settingsFile, _settings);
        WriteLog($"Selected profile: {profile.Name}.");
        RefreshInstalledMods();
        if (ProfileCardsList is not null && !ReferenceEquals(ProfileCardsList.SelectedItem, profile))
            ProfileCardsList.SelectedItem = profile;
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || ProfileCombo.SelectedItem is not LauncherProfile profile)
            return;

        ApplyProfile(profile);
    }

    private void VersionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || _activeProfile is null)
            return;

        var selected = VersionCombo.SelectedItem as string;
        var version = string.IsNullOrWhiteSpace(selected) ? VersionCombo.Text.Trim() : selected;
        if (string.IsNullOrWhiteSpace(version))
            return;

        _activeProfile.Version = version;
        SaveProfiles();
    }

    private void LoaderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || _activeProfile is null ||
            LoaderCombo.SelectedItem is not ComboBoxItem item)
            return;

        _activeProfile.Loader = item.Tag?.ToString() ?? "Vanilla";
        SaveProfiles();
        WriteLog($"Selected loader: {_activeProfile.Loader}.");
    }

    private void RamCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || _activeProfile is null ||
            RamCombo.SelectedItem is not ComboBoxItem item ||
            !int.TryParse(item.Tag?.ToString(), out var value))
            return;

        var safeMaximum = GetSafeRamMaximumMb();
        if (value > safeMaximum)
        {
            var safeItem = RamCombo.Items.OfType<ComboBoxItem>()
                .Where(option => int.TryParse(option.Tag?.ToString(), out var amount) && amount <= safeMaximum)
                .LastOrDefault();
            MessageBox.Show(
                $"على جهاز بذاكرة {_totalRamMb / 1024d:0.#} GB، لا ننصح بتخصيص أكثر من نصف الذاكرة للعبة. تم اختيار الحد الآمن.",
                "KOKI Performance", MessageBoxButton.OK, MessageBoxImage.Information);
            _loadingProfile = true;
            if (safeItem is not null) RamCombo.SelectedItem = safeItem;
            _loadingProfile = false;
            if (safeItem is null || !int.TryParse(safeItem.Tag?.ToString(), out value)) return;
        }

        _maximumRamMb = value;
        _activeProfile.RamMb = value;
        SaveProfiles();
    }

    private void CreateProfile_Click(object sender, RoutedEventArgs e)
    {
        var name = NewProfileNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("اكتب اسمًا للملف الشخصي أولاً.", "KOKI CLIENT",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_profiles.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show("يوجد ملف شخصي بهذا الاسم بالفعل.", "KOKI CLIENT",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var profile = new LauncherProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Version = string.IsNullOrWhiteSpace(VersionCombo.Text) ? "1.21.11" : VersionCombo.Text.Trim(),
            RamMb = _maximumRamMb
        };

        EnsureProfileDirectory(profile);
        _profiles.Add(profile);
        _profileCards.Add(profile);
        SaveProfiles();
        ProfileCombo.Items.Refresh();
        ProfileCardsList.Items.Refresh();
        ProfileCombo.SelectedItem = profile;
        ProfileCardsList.SelectedItem = profile;
        NewProfileNameBox.Clear();
        WriteLog($"Created profile: {profile.Name}.");
    }


    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_activeProfile is null || _profiles.Count <= 1)
        {
            MessageBox.Show(
                "يجب أن تحتفظ بملف شخصي واحد على الأقل.",
                "KOKI CLIENT",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var profileToDelete = _activeProfile;
        var answer = MessageBox.Show(
            $"هل تريد حذف ملف KOKI الشخصي '{profileToDelete.Name}' من القائمة؟\n\nلن نحذف مجلد اللعبة أو العوالم أو المودات من جهازك.",
            "تأكيد حذف الملف الشخصي",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes)
            return;

        _profiles.Remove(profileToDelete);
        _profileCards.Remove(profileToDelete);
        SaveProfiles();
        ProfileCombo.Items.Refresh();
        ProfileCardsList.Items.Refresh();
        ProfileCombo.SelectedIndex = 0;

        WriteLog($"Removed profile entry '{profileToDelete.Name}'. Game files were preserved.");
        StatusText.Text = "تم حذف الملف من القائمة. ملفات اللعبة والعوالم محفوظة.";
        RefreshLogPreview();
    }

    private async void RefreshVersions_Click(object sender, RoutedEventArgs e)
    {
        await RefreshVersionsAsync();
    }

    private async Task RefreshVersionsAsync()
    {
        if (_busy || _activeProfile is null)
            return;

        SetBusy(true);
        StatusText.Text = "يتم تحميل قائمة إصدارات Minecraft الرسمية...";
        ProgressMessage.Text = "الاتصال بخوادم بيانات Minecraft.";
        try
        {
            var launcher = CreateMinecraftLauncher();
            var available = await launcher.GetAllVersionsAsync();
            var names = available
                .Where(v => string.Equals(
                    Convert.ToString(v.Type),
                    "Release",
                    StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(v => v.ReleaseTime)
                .Select(v => v.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            _versions.Clear();
            foreach (var name in names)
                _versions.Add(name);

            if (!_versions.Contains("1.21.11"))
                _versions.Insert(0, "1.21.11");

            var current = _activeProfile.Version;
            VersionCombo.Text = _versions.Contains(current) ? current : "1.21.11";
            _activeProfile.Version = VersionCombo.Text;
            SaveProfiles();

            StatusText.Text = $"تم تحميل {names.Count:N0} إصدار Release من القائمة الرسمية.";
            ProgressMessage.Text = "اختر الإصدار الذي تريد تثبيته أو تشغيله.";
            WriteLog($"Loaded {names.Count} official release version entries.");
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذر تحميل قائمة الإصدارات. تحقق من الإنترنت.";
            ProgressMessage.Text = ex.Message;
            WriteException("Version refresh failed", ex);
            if (!_versions.Contains("1.21.11"))
                _versions.Insert(0, "1.21.11");
            VersionCombo.Text = _activeProfile.Version;
        }
        finally
        {
            SetBusy(false);
            RefreshLogPreview();
        }
    }

    private JELoginHandler GetLoginHandler()
    {
        _loginHandler ??= new JELoginHandlerBuilder()
            .WithAccountManager(_accountsFile)
            .Build();
        return _loginHandler;
    }

    private void RefreshSavedAccounts()
    {
        try
        {
            var identifiers = GetLoginHandler().AccountManager.GetAccounts()
                .Select(account => account.Identifier)
                .Where(identifier => !string.IsNullOrWhiteSpace(identifier))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(identifier => identifier, StringComparer.OrdinalIgnoreCase)
                .ToList();

            SavedAccountsCombo.ItemsSource = identifiers;
            if (identifiers.Count > 0 && SavedAccountsCombo.SelectedIndex < 0)
                SavedAccountsCombo.SelectedIndex = 0;
            LoginSavedButton.IsEnabled = identifiers.Count > 0 && !_busy;
        }
        catch (Exception ex)
        {
            WriteException("Loading saved Microsoft accounts failed", ex);
            LoginSavedButton.IsEnabled = false;
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;

        SetBusy(true);
        StatusText.Text = "يتم فتح تسجيل دخول Microsoft الرسمي...";
        ProgressMessage.Text = "سجّل الدخول في نافذة Microsoft الآمنة. لا تدخل كلمة المرور في KOKI نفسه.";

        try
        {
            _session = await GetLoginHandler().AuthenticateInteractively();
            await ApplyAuthenticatedSessionAsync();
            RefreshSavedAccounts();
        }
        catch (Exception ex)
        {
            _session = null;
            HeaderAccountText.Text = "غير مسجّل";
            PlayButton.IsEnabled = false;
            RefreshSkinButton.IsEnabled = false;
            StatusText.Text = "تعذر تسجيل الدخول. راجع سجل التشخيص.";
            ProgressMessage.Text = ex.Message;
            WriteException("Microsoft sign-in failed", ex);
            MessageBox.Show(
                "لم يكتمل تسجيل الدخول. تأكد من اتصال الإنترنت وأن الحساب يملك Minecraft: Java Edition.\n\n" + ex.Message,
                "KOKI CLIENT — تسجيل الدخول",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            SetBusy(false);
            RefreshSavedAccounts();
            RefreshLogPreview();
        }
    }

    private async void LoginSavedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || SavedAccountsCombo.SelectedItem is not string identifier)
            return;

        SetBusy(true);
        StatusText.Text = "يتم تسجيل الدخول بالحساب المحفوظ...";
        ProgressMessage.Text = "يتم تجديد جلسة Microsoft بطريقة آمنة.";

        try
        {
            var handler = GetLoginHandler();
            var account = handler.AccountManager.GetAccounts()
                .FirstOrDefault(item => string.Equals(item.Identifier, identifier, StringComparison.OrdinalIgnoreCase));

            if (account is null)
                throw new InvalidOperationException("لم يعد الحساب موجودًا في قائمة الحسابات المحفوظة.");

            _session = await handler.Authenticate(account);
            await ApplyAuthenticatedSessionAsync();
        }
        catch (Exception ex)
        {
            _session = null;
            HeaderAccountText.Text = "تحتاج إلى تسجيل الدخول مجددًا";
            PlayButton.IsEnabled = false;
            RefreshSkinButton.IsEnabled = false;
            StatusText.Text = "تعذر تجديد جلسة الحساب المحفوظ.";
            ProgressMessage.Text = ex.Message;
            WriteException("Saved Microsoft account sign-in failed", ex);
        }
        finally
        {
            SetBusy(false);
            RefreshSavedAccounts();
            RefreshLogPreview();
        }
    }

    private async Task ApplyAuthenticatedSessionAsync()
    {
        if (_session is null)
            throw new InvalidOperationException("Microsoft did not return a game session.");

        HeaderAccountText.Text = _session.Username ?? "Minecraft Player";
        SkinPlayerNameText.Text = HeaderAccountText.Text;
        LoginButton.Content = "إضافة حساب Microsoft";
        PlayButton.IsEnabled = true;
        RefreshSkinButton.IsEnabled = true;
        StatusText.Text = $"تم تسجيل الدخول باسم {_session.Username}.";
        ProgressMessage.Text = "يتم تحميل سكن Minecraft الرسمي...";

        try
        {
            _minecraftProfile = await MinecraftProfileService.GetCurrentProfileAsync(_session);
            SkinPlayerNameText.Text = _minecraftProfile.Name;
            SkinVariantText.Text = string.Equals(_minecraftProfile.SkinVariant, "SLIM", StringComparison.OrdinalIgnoreCase)
                ? "Alex model · Slim"
                : "Steve model · Classic";
            if (!string.IsNullOrWhiteSpace(_minecraftProfile.SkinTextureUrl))
            {
                await LoadSkinRenderAsync(_minecraftProfile.SkinTextureUrl,
                    string.Equals(_minecraftProfile.SkinVariant, "SLIM", StringComparison.OrdinalIgnoreCase));
                SkinVariantText.Text = "اسحب بالفأرة لتدوير السكن · عجلة الفأرة للتقريب";
            }
            else
            {
                SkinViewer.ClearSkin();
                LooksSkinViewer.ClearSkin();
                SkinVariantText.Text = "لا يوجد سكن مخصص لهذا الحساب.";
            }
            WriteLog($"Loaded Minecraft profile {_minecraftProfile.Name} ({_minecraftProfile.Id}).");
        }
        catch (Exception ex)
        {
            SkinVariantText.Text = "تعذر تحميل معاينة السكن";
            WriteException("Loading authenticated Minecraft skin failed", ex);
            ProgressMessage.Text = "تم تسجيل الدخول، لكن تعذر جلب السكن الآن.";
        }

        ProgressMessage.Text = "الحساب جاهز. اختر نسختك واضغط العب الآن.";
    }

    private Task LoadSkinRenderAsync(string textureUrl, bool slim)
    {
        return Task.WhenAll(
            SkinViewer.LoadSkinAsync(textureUrl, slim),
            LooksSkinViewer.LoadSkinAsync(textureUrl, slim));
    }

    private async void RefreshSkin_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null || _busy)
            return;

        SetBusy(true);
        try
        {
            _minecraftProfile = await MinecraftProfileService.GetCurrentProfileAsync(_session);
            if (string.IsNullOrWhiteSpace(_minecraftProfile.SkinTextureUrl))
                throw new InvalidDataException("لا يوجد رابط سكن لهذا الحساب.");
            var slim = string.Equals(_minecraftProfile.SkinVariant, "SLIM", StringComparison.OrdinalIgnoreCase);
            await LoadSkinRenderAsync(_minecraftProfile.SkinTextureUrl, slim);
            SkinVariantText.Text = slim ? "Alex model · Slim · اسحب للتدوير" : "Steve model · Classic · اسحب للتدوير";
            StatusText.Text = "تم تحديث السكن ثلاثي الأبعاد.";
        }
        catch (Exception ex)
        {
            WriteException("Skin refresh failed", ex);
            StatusText.Text = "تعذر تحديث السكن الآن.";
        }
        finally
        {
            SetBusy(false);
            RefreshLogPreview();
        }
    }

    private async void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        await InstallSelectedVersionAsync();
    }

    private async Task<bool> InstallSelectedVersionAsync()
    {
        if (_busy || _activeProfile is null)
            return false;

        var version = GetSelectedVersion();
        if (string.IsNullOrWhiteSpace(version))
        {
            StatusText.Text = "اختر إصدار Minecraft أولاً.";
            return false;
        }

        SetBusy(true);
        InstallProgress.Value = 0;
        ProgressPercentText.Text = "0%";
        StatusText.Text = $"يتم تثبيت أو إصلاح Minecraft {version}...";
        ProgressMessage.Text = "يتم فحص الملفات وتنزيل الناقص أو التالف.";

        try
        {
            var launcher = CreateMinecraftLauncher();
            AttachProgressEvents(launcher);

            var gameTarget = await PrepareSelectedGameAsync(version);
            await launcher.InstallAsync(gameTarget);

            InstallProgress.Value = 100;
            ProgressPercentText.Text = "100%";
            StatusText.Text = $"تم تجهيز Minecraft {version} بنجاح.";
            ProgressMessage.Text = "كل الملفات المطلوبة جاهزة.";
            WriteLog($"Install/repair finished for {version} in profile {_activeProfile.Name}.");
            return true;
        }
        catch (Exception ex)
        {
            StatusText.Text = "فشل تثبيت الملفات. افتح سجل التشخيص لمعرفة السبب.";
            ProgressMessage.Text = ex.Message;
            WriteException("Minecraft install/repair failed", ex);
            MessageBox.Show(
                "تعذر تجهيز ملفات Minecraft. تحقق من الإنترنت ومساحة التخزين، ثم راجع سجل KOKI.\n\n" + ex.Message,
                "KOKI CLIENT — فشل التثبيت",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return false;
        }
        finally
        {
            SetBusy(false);
            RefreshLogPreview();
        }
    }

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null)
        {
            MessageBox.Show("سجّل الدخول بحساب Microsoft أولاً.", "KOKI CLIENT",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_busy || _activeProfile is null)
            return;

        var version = GetSelectedVersion();
        if (string.IsNullOrWhiteSpace(version))
        {
            StatusText.Text = "اختر إصدار Minecraft أولاً.";
            return;
        }

        SetBusy(true);
        InstallProgress.Value = 0;
        ProgressPercentText.Text = "0%";
        StatusText.Text = $"يتم تجهيز Minecraft {version} للتشغيل...";
        ProgressMessage.Text = "سيتم فحص الملفات وتنزيل الناقص قبل تشغيل اللعبة.";

        try
        {
            var launcher = CreateMinecraftLauncher();
            AttachProgressEvents(launcher);

            var gameTarget = await PrepareSelectedGameAsync(version);
            await launcher.InstallAsync(gameTarget);

            ProgressMessage.Text = "اكتمل فحص الملفات. يتم تشغيل Minecraft...";
            var options = new MLaunchOption
            {
                Session = _session,
                MaximumRamMb = _maximumRamMb
            };

            var process = await launcher.BuildProcessAsync(gameTarget, options);
            process.Start();

            InstallProgress.Value = 100;
            ProgressPercentText.Text = "100%";
            StatusText.Text = $"تم تشغيل Minecraft {version}.";
            ProgressMessage.Text = "اللعبة تعمل في نافذتها الخاصة.";
            WriteLog($"Minecraft {version} started. RAM={_maximumRamMb} MB; profile={_activeProfile.Name}.");
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذر تشغيل Minecraft. افتح سجل التشخيص.";
            ProgressMessage.Text = ex.Message;
            WriteException("Minecraft launch failed", ex);
            MessageBox.Show(
                "تعذر تشغيل Minecraft. قد تحتاج نسخة المحرك إلى اختبار إضافي مع هذا الإصدار.\n\n" + ex.Message,
                "KOKI CLIENT — خطأ التشغيل",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
            RefreshLogPreview();
        }
    }

    private async Task<string> PrepareSelectedGameAsync(string baseVersion)
    {
        if (_activeProfile is null)
            throw new InvalidOperationException("No active profile selected.");

        if (!string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase))
            return baseVersion;

        ProgressMessage.Text = $"يتم تجهيز Fabric لـ Minecraft {baseVersion}...";
        WriteLog($"Installing latest Fabric loader for Minecraft {baseVersion}.");

        var path = new MinecraftPath(_activeProfile.GameDirectory);
        using var httpClient = new HttpClient();
        var fabricInstaller = new FabricInstaller(httpClient);
        var fabricProfileId = await fabricInstaller.Install(baseVersion, path);

        _activeProfile.InstalledVersion = fabricProfileId;
        SaveProfiles();
        WriteLog($"Fabric profile ready: {fabricProfileId}.");
        return fabricProfileId;
    }


    private string GetSelectedProjectType()
    {
        return (ModProjectTypeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "mod";
    }

    private async void SearchMods_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _activeProfile is null)
            return;

        var projectType = GetSelectedProjectType();
        if (projectType == "mod" &&
            !string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase))
        {
            ModSearchStatus.Text = "المودات تحتاج ملف لعب يستخدم Fabric. اختر Fabric أو غيّر نوع البحث إلى Shaders أو Resource Packs.";
            return;
        }

        var query = ModSearchBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            ModSearchStatus.Text = "اكتب اسم المشروع الذي تريد البحث عنه.";
            return;
        }

        SetBusy(true);
        _modResults.Clear();
        InstallModButton.IsEnabled = false;
        ModSearchStatus.Text = $"يتم البحث في Modrinth عن {GetProjectTypeLabel(projectType)} المتوافقة مع Minecraft {GetSelectedVersion()}...";
        try
        {
            var results = await ModrinthService.SearchProjectsAsync(
                query, GetSelectedVersion(), projectType);
            foreach (var project in results)
                _modResults.Add(project);

            ModSearchStatus.Text = results.Count == 0
                ? "لم نجد نتائج متوافقة. جرّب كلمة أخرى أو إصدار Minecraft مختلفًا."
                : $"وجدنا {results.Count} نتيجة. تظهر الأيقونات وعدد التنزيلات؛ اختر واحدة لعرض التفاصيل.";
            WriteLog($"Modrinth {projectType} search returned {results.Count} results for '{query}'.");
        }
        catch (Exception ex)
        {
            ModSearchStatus.Text = "تعذر البحث في Modrinth. تحقق من الإنترنت.";
            WriteException("Modrinth search failed", ex);
        }
        finally
        {
            SetBusy(false);
            RefreshLogPreview();
        }
    }

    private static string GetProjectTypeLabel(string projectType) => projectType switch
    {
        "shader" => "الشيدرز",
        "resourcepack" => "حزم الموارد",
        _ => "المودات"
    };

    private void ModsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModsList.SelectedItem is not ModrinthProject project)
        {
            SelectedModTitle.Text = "لم تختر مشروعًا";
            SelectedModDescription.Text = "اختر مودًا أو Shader أو حزمة موارد لعرض التفاصيل.";
            SelectedModDownloads.Text = "";
            SelectedModIcon.Source = null;
            InstallModButton.IsEnabled = false;
            return;
        }

        SelectedModTitle.Text = project.Title;
        SelectedModDescription.Text = project.Description;
        SelectedModDownloads.Text = $"{project.Downloads:N0} تحميل · {project.Author ?? "Modrinth"}";
        try
        {
            SelectedModIcon.Source = string.IsNullOrWhiteSpace(project.IconUrl)
                ? null
                : new BitmapImage(new Uri(project.IconUrl, UriKind.Absolute));
        }
        catch
        {
            SelectedModIcon.Source = null;
        }

        var type = GetSelectedProjectType();
        InstallModButton.IsEnabled = !_busy &&
            (_activeProfile is not null) &&
            (type != "mod" || string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase));
    }

    private async void InstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _activeProfile is null || ModsList.SelectedItem is not ModrinthProject project)
            return;

        var projectType = GetSelectedProjectType();
        if (projectType == "mod" &&
            !string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase))
        {
            ModSearchStatus.Text = "اختر Fabric لتثبيت المودات. الشيدرز وحزم الموارد لا تحتاج إلى Fabric.";
            return;
        }

        var folderName = projectType switch
        {
            "shader" => "shaderpacks",
            "resourcepack" => "resourcepacks",
            _ => "mods"
        };

        SetBusy(true);
        InstallModButton.IsEnabled = false;
        var destination = Path.Combine(_activeProfile.GameDirectory, folderName);
        var progress = new Progress<string>(message =>
        {
            ProgressMessage.Text = message;
            ModSearchStatus.Text = message;
        });

        try
        {
            var installedPath = await ModrinthService.InstallLatestCompatibleAsync(
                project, GetSelectedVersion(), projectType, destination, progress);
            if (projectType == "mod") RefreshInstalledMods();
            StatusText.Text = $"تم تثبيت {project.Title}.";
            ModSearchStatus.Text = $"تم التثبيت: {Path.GetFileName(installedPath)}";
            WriteLog($"Installed Modrinth {projectType} project {project.ProjectId} into {_activeProfile.Name}.");
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذر تثبيت المشروع.";
            ModSearchStatus.Text = ex.Message;
            WriteException($"Modrinth install failed for {project.ProjectId}", ex);
            MessageBox.Show(
                "تعذر تثبيت الملف. لم نحتفظ به إذا فشل التحقق من SHA-512.\n\n" + ex.Message,
                "KOKI CLIENT — Modrinth",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            SetBusy(false);
            InstallModButton.IsEnabled = ModsList.SelectedItem is ModrinthProject &&
                _activeProfile is not null &&
                (GetSelectedProjectType() != "mod" ||
                 string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase));
            RefreshLogPreview();
        }
    }

    private void OpenModsFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_activeProfile is null)
            return;

        var folderName = GetSelectedProjectType() switch
        {
            "shader" => "shaderpacks",
            "resourcepack" => "resourcepacks",
            _ => "mods"
        };
        var targetDirectory = Path.Combine(_activeProfile.GameDirectory, folderName);
        Directory.CreateDirectory(targetDirectory);
        OpenInExplorer(targetDirectory);
    }

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || !int.TryParse(button.Tag?.ToString(), out var index))
            return;

        MainNavTabControl.SelectedIndex = Math.Clamp(index, 0, MainNavTabControl.Items.Count - 1);
        var nav = new[]
        {
            PlayNavButton, ProfilesNavButton, ExploreNavButton, ChatNavButton,
            LooksNavButton, ServersNavButton, StoreNavButton, SettingsNavButton
        };

        foreach (var item in nav)
        {
            item.Background = new SolidColorBrush(Color.FromRgb(9, 11, 14));
            item.Foreground = new SolidColorBrush(Color.FromRgb(139, 146, 158));
        }

        button.Background = new SolidColorBrush(Color.FromRgb(30, 35, 44));
        button.Foreground = Brushes.White;

        if (index == 5)
            RefreshServersStatus();
        if (index == 1)
            RefreshProfileCards();
        if (index == 2)
            RefreshInstalledMods();
    }

    private void NavigateServers_Click(object sender, RoutedEventArgs e)
    {
        MainNavTabControl.SelectedIndex = 5;
        Navigate_Click(ServersNavButton, e);
    }

    private void OpenCurseForge_Click(object sender, RoutedEventArgs e)
    {
        var query = Uri.EscapeDataString(ModSearchBox.Text.Trim());
        var url = string.IsNullOrWhiteSpace(query)
            ? "https://www.curseforge.com/minecraft/search"
            : $"https://www.curseforge.com/minecraft/search?search={query}";

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            ModSearchStatus.Text = "تم فتح CurseForge في المتصفح. التثبيت المباشر من CurseForge غير مربوط داخل KOKI بعد.";
        }
        catch (Exception ex)
        {
            WriteException("Opening CurseForge website failed", ex);
            ModSearchStatus.Text = "تعذر فتح CurseForge في المتصفح.";
        }
    }

    private void OpenChangelog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(
                "https://github.com/chakib5113-coder/kokiclient/releases")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            WriteException("Opening KOKI release notes failed", ex);
            MessageBox.Show("تعذر فتح صفحة تحديثات KOKI.\n\n" + ex.Message,
                "KOKI CLIENT", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void RefreshProfileCards()
    {
        if (ProfileCardsList is null)
            return;

        var query = ProfileSearchBox.Text.Trim();
        var selected = ProfileCardsList.SelectedItem as LauncherProfile;
        _profileCards.Clear();

        foreach (var profile in _profiles.Where(item =>
            string.IsNullOrWhiteSpace(query) ||
            item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Version.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Loader.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            _profileCards.Add(profile);
        }

        if (selected is not null && _profileCards.Contains(selected))
            ProfileCardsList.SelectedItem = selected;
    }

    private void ProfileSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshProfileCards();
    }

    private void ProfileCardsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || _busy || ProfileCardsList.SelectedItem is not LauncherProfile profile)
            return;

        ProfileCombo.SelectedItem = profile;
    }

    private void OpenSelectedProfile_Click(object sender, RoutedEventArgs e)
    {
        var selected = sender is Button button && button.DataContext is LauncherProfile cardProfile
            ? cardProfile
            : ProfileCardsList.SelectedItem as LauncherProfile ?? _activeProfile;
        if (selected is null)
            return;

        ProfileCombo.SelectedItem = selected;
        MainNavTabControl.SelectedIndex = 0;
        Navigate_Click(PlayNavButton, e);
    }

    private void ExploreCardProfile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is LauncherProfile profile)
            ProfileCombo.SelectedItem = profile;
        else if (ProfileCardsList.SelectedItem is LauncherProfile selected)
            ProfileCombo.SelectedItem = selected;

        MainNavTabControl.SelectedIndex = 2;
        Navigate_Click(ExploreNavButton, e);
    }

    private void DeleteCardProfile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is LauncherProfile profile)
            ProfileCombo.SelectedItem = profile;

        DeleteProfile_Click(sender, e);
        RefreshProfileCards();
    }

    private void OpenCardProfileFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not LauncherProfile profile)
            return;

        EnsureProfileDirectory(profile);
        OpenInExplorer(profile.GameDirectory);
    }

    private List<FavoriteServer> LoadFavoriteServers()
    {
        try
        {
            if (!File.Exists(_serversFile))
                return [];

            var loaded = JsonSerializer.Deserialize<List<FavoriteServer>>(
                File.ReadAllText(_serversFile),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return loaded?
                .Where(server => !string.IsNullOrWhiteSpace(server.Name) &&
                                 IsValidServerAddress(server.Address))
                .GroupBy(server => server.Address, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList() ?? [];
        }
        catch (Exception ex)
        {
            WriteException("Loading favorite servers failed", ex);
            try
            {
                if (File.Exists(_serversFile))
                    File.Copy(_serversFile, _serversFile + ".backup", overwrite: true);
            }
            catch { }
            return [];
        }
    }

    private static bool IsValidServerAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Length > 255 ||
            address.Any(char.IsWhiteSpace) || address.Contains('/') || address.Contains('\\'))
            return false;

        string host = address;
        string? portText = null;

        if (address.StartsWith("[", StringComparison.Ordinal))
        {
            var close = address.IndexOf(']');
            if (close < 2)
                return false;
            host = address[1..close];
            if (close + 1 < address.Length)
            {
                if (address[close + 1] != ':')
                    return false;
                portText = address[(close + 2)..];
            }
            if (Uri.CheckHostName(host) != UriHostNameType.IPv6)
                return false;
        }
        else
        {
            var firstColon = address.IndexOf(':');
            var lastColon = address.LastIndexOf(':');
            if (firstColon >= 0)
            {
                if (firstColon != lastColon)
                    return false; // IPv6 must use square brackets.
                host = address[..firstColon];
                portText = address[(firstColon + 1)..];
            }

            if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
                return false;
        }

        if (portText is not null &&
            (!int.TryParse(portText, out var port) || port is < 1 or > 65535))
            return false;

        return true;
    }

    private void SaveFavoriteServers()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_serversFile)!);
            var temporary = _serversFile + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(
                _favoriteServers,
                new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, _serversFile, overwrite: true);
        }
        catch (Exception ex)
        {
            WriteException("Saving favorite servers failed", ex);
            ServerStatusText.Text = "تعذر حفظ قائمة السيرفرات.";
        }
    }

    private void RefreshServersStatus()
    {
        if (ServerStatusText is null)
            return;

        ServerStatusText.Text = _favoriteServers.Count == 0
            ? "لا توجد سيرفرات محفوظة. أضف عنوان سيرفرك بالأعلى."
            : $"لديك {_favoriteServers.Count} سيرفر محفوظ في هذا الجهاز.";
    }

    private void AddServer_Click(object sender, RoutedEventArgs e)
    {
        var name = ServerNameBox.Text.Trim();
        var address = ServerAddressBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(name))
            name = address;

        if (!IsValidServerAddress(address))
        {
            MessageBox.Show(
                "اكتب عنوانًا صالحًا مثل play.example.net أو 123.123.123.123:25565.",
                "KOKI Servers", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_favoriteServers.Any(server =>
            string.Equals(server.Address, address, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show("هذا السيرفر موجود في قائمتك بالفعل.",
                "KOKI Servers", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _favoriteServers.Add(new FavoriteServer { Name = name, Address = address });
        SaveFavoriteServers();
        HomeServersList.Items.Refresh();
        ServersPageList.Items.Refresh();
        HomeServersList.SelectedIndex = _favoriteServers.Count - 1;
        ServersPageList.SelectedIndex = _favoriteServers.Count - 1;
        ServerStatusText.Text = $"تم حفظ {name}.";
        WriteLog($"Added favorite server '{name}' ({address}).");

        ServerNameBox.Clear();
        ServerAddressBox.Clear();
    }

    private void HomeServersList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HomeServersList.SelectedItem is FavoriteServer selected &&
            !ReferenceEquals(ServersPageList.SelectedItem, selected))
            ServersPageList.SelectedItem = selected;
    }

    private void ServersPageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = ServersPageList.SelectedItem as FavoriteServer;
        if (selected is not null)
            ServerStatusText.Text = $"{selected.Name} · {selected.Address}";
    }

    private void CopyHomeServer_Click(object sender, RoutedEventArgs e)
    {
        if (HomeServersList.SelectedItem is not FavoriteServer selected)
        {
            MessageBox.Show("اختر سيرفرًا من القائمة أولاً.",
                "KOKI Servers", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(selected.Address);
        StatusText.Text = $"تم نسخ عنوان {selected.Name}.";
    }

    private void CopyServerAddress_Click(object sender, RoutedEventArgs e)
    {
        var selected = ServersPageList.SelectedItem as FavoriteServer
            ?? HomeServersList.SelectedItem as FavoriteServer;

        if (selected is null)
        {
            MessageBox.Show("اختر سيرفرًا من القائمة أولاً.",
                "KOKI Servers", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(selected.Address);
        ServerStatusText.Text = $"تم نسخ العنوان: {selected.Address}";
        WriteLog($"Copied favorite server address: {selected.Address}");
    }

    private void RemoveServer_Click(object sender, RoutedEventArgs e)
    {
        var selected = ServersPageList.SelectedItem as FavoriteServer
            ?? HomeServersList.SelectedItem as FavoriteServer;

        if (selected is null)
            return;

        _favoriteServers.Remove(selected);
        SaveFavoriteServers();
        HomeServersList.Items.Refresh();
        ServersPageList.Items.Refresh();
        RefreshServersStatus();
        WriteLog($"Removed favorite server '{selected.Name}'.");
    }

    private void RefreshInstalledMods_Click(object sender, RoutedEventArgs e)
    {
        RefreshInstalledMods();
    }

    private void RefreshInstalledMods()
    {
        _installedMods.Clear();
        if (_activeProfile is null)
        {
            InstalledModsStatus.Text = "اختر ملف لعب أولاً.";
            return;
        }

        var modsDirectory = Path.Combine(_activeProfile.GameDirectory, "mods");
        Directory.CreateDirectory(modsDirectory);
        var files = Directory.EnumerateFiles(modsDirectory, "*.jar")
            .Concat(Directory.EnumerateFiles(modsDirectory, "*.jar.disabled"))
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var enabled = name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
            var display = enabled ? name : name[..^".disabled".Length];
            _installedMods.Add(new InstalledModEntry
            {
                FullPath = file,
                FileName = name,
                DisplayName = $"{(enabled ? "● مفعّل" : "○ معطّل")}  ·  {display}",
                IsEnabled = enabled
            });
        }

        InstalledModsStatus.Text = _installedMods.Count == 0
            ? "لا توجد ملفات مودات في هذا الملف بعد."
            : $"عدد الملفات: {_installedMods.Count} · المفعّل: {_installedMods.Count(item => item.IsEnabled)} · المعطّل: {_installedMods.Count(item => !item.IsEnabled)}";
        ToggleInstalledModButton.IsEnabled = InstalledModsList.SelectedItem is InstalledModEntry && !_busy;
        RemoveInstalledModButton.IsEnabled = InstalledModsList.SelectedItem is InstalledModEntry && !_busy;
    }

    private void InstalledModsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = InstalledModsList.SelectedItem is InstalledModEntry;
        ToggleInstalledModButton.IsEnabled = selected && !_busy;
        RemoveInstalledModButton.IsEnabled = selected && !_busy;
    }

    private void ToggleInstalledMod_Click(object sender, RoutedEventArgs e)
    {
        if (InstalledModsList.SelectedItem is not InstalledModEntry entry)
            return;

        try
        {
            var target = entry.IsEnabled
                ? entry.FullPath + ".disabled"
                : entry.FullPath[..^".disabled".Length];

            if (File.Exists(target))
                throw new IOException("يوجد ملف بالاسم نفسه بالفعل.");

            File.Move(entry.FullPath, target);
            WriteLog($"{(entry.IsEnabled ? "Disabled" : "Enabled")} mod file: {Path.GetFileName(target)}");
            RefreshInstalledMods();
        }
        catch (Exception ex)
        {
            WriteException("Toggling installed mod failed", ex);
            MessageBox.Show("تعذر تغيير حالة المود.\n\n" + ex.Message,
                "KOKI Mods", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RemoveInstalledMod_Click(object sender, RoutedEventArgs e)
    {
        if (InstalledModsList.SelectedItem is not InstalledModEntry entry)
            return;

        var answer = MessageBox.Show(
            $"هل تريد حذف هذا الملف من مجلد Mods؟\n\n{entry.FileName}\n\nلن نحذف أي عالم أو ملف آخر.",
            "تأكيد حذف المود", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
            return;

        try
        {
            if (File.Exists(entry.FullPath))
                File.Delete(entry.FullPath);
            WriteLog($"Removed installed mod file: {entry.FileName}");
            RefreshInstalledMods();
        }
        catch (Exception ex)
        {
            WriteException("Removing installed mod failed", ex);
            MessageBox.Show("تعذر حذف الملف.\n\n" + ex.Message,
                "KOKI Mods", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void InstallPerformancePreset_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _activeProfile is null)
            return;

        var version = GetSelectedVersion();
        if (string.IsNullOrWhiteSpace(version))
        {
            PerformanceStatusText.Text = "اختر إصدار Minecraft أولاً من الصفحة الرئيسية.";
            return;
        }

        if (!string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase))
        {
            LoaderCombo.SelectedIndex = 1;
            PerformanceStatusText.Text = "تم اختيار Fabric لهذا الملف؛ سيتم تجهيز المحرك عند تشغيل اللعبة.";
        }

        SetBusy(true);
        InstallPerformancePresetButton.IsEnabled = false;
        PerformanceStatusText.Text = $"يتم جلب مودات الأداء المتوافقة مع Minecraft {version}...";
        var progress = new Progress<string>(message =>
        {
            PerformanceStatusText.Text = message;
            ProgressMessage.Text = message;
        });

        try
        {
            var modsDirectory = Path.Combine(_activeProfile.GameDirectory, "mods");
            var result = await ModrinthService.InstallPerformancePresetAsync(
                version, modsDirectory, progress);
            RefreshInstalledMods();

            var summary = new List<string>();
            summary.Add($"تم تثبيت: {result.Installed.Count}");
            summary.AddRange(result.Installed.Select(item => "✓ " + item));
            summary.Add($"تم تجاوز: {result.Skipped.Count}");
            summary.AddRange(result.Skipped.Select(item => "• " + item));
            PerformanceStatusText.Text = string.Join(Environment.NewLine, summary);
            StatusText.Text = result.Installed.Count > 0
                ? $"تم تثبيت {result.Installed.Count} من مودات حزمة الأداء."
                : "لم يتم تثبيت مودات؛ لم نجد إصدارات متوافقة لهذا الإصدار.";

            WriteLog($"Performance preset for {version}: {result.Installed.Count} installed, {result.Skipped.Count} skipped.");
        }
        catch (Exception ex)
        {
            PerformanceStatusText.Text = "توقفت عملية التثبيت بسبب خطأ. راجع سجل التشخيص.";
            WriteException("Performance preset installation failed", ex);
            MessageBox.Show("تعذر إكمال حزمة الأداء.\n\n" + ex.Message,
                "KOKI Performance", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            SetBusy(false);
            RefreshLogPreview();
        }
    }

    private void RunDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        var lines = new List<string>
        {
            $"النظام: Windows {Environment.OSVersion.Version}",
            $"المعالج: {Environment.ProcessorCount} مسارات تنفيذ",
            $"الذاكرة المكتشفة: {_totalRamMb / 1024d:0.#} GB",
            $"ذاكرة اللعبة الحالية: {_maximumRamMb / 1024d:0.#} GB",
            $"ذاكرة اللعبة الموصى بها: {GetRecommendedRamMb() / 1024d:0.#} GB"
        };

        try
        {
            var root = Path.GetPathRoot(_dataDirectory);
            if (!string.IsNullOrWhiteSpace(root))
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady)
                {
                    var freeGb = drive.AvailableFreeSpace / 1024d / 1024d / 1024d;
                    lines.Add($"المساحة الحرة على {root}: {freeGb:0.0} GB {(freeGb < 10 ? "⚠ منخفضة" : "✓ جيدة")}");
                }
            }
        }
        catch (Exception ex)
        {
            lines.Add("تعذر قراءة مساحة القرص: " + ex.Message);
        }

        lines.Add($"ملف اللعب: {(_activeProfile?.Name ?? "لا يوجد")}");
        lines.Add($"مجلد اللعبة موجود: {(_activeProfile is not null && Directory.Exists(_activeProfile.GameDirectory) ? "نعم" : "لا")}");
        lines.Add($"تسجيل الدخول: {(_session is not null ? "تم" : "غير مسجل")}");
        lines.Add("ملاحظة: هذا فحص تشخيصي، وليس اختبار FPS داخل اللعبة.");

        DiagnosticText.Text = string.Join(Environment.NewLine, lines);
        WriteLog("System diagnostics completed.");
    }

    private int GetRecommendedRamMb()
    {
        if (_totalRamMb >= 32768) return 6144;
        if (_totalRamMb >= 16384) return 4096;
        if (_totalRamMb >= 8192) return 3072;
        return 2048;
    }

    private int GetSafeRamMaximumMb()
    {
        return Math.Max(2048, _totalRamMb / 2);
    }

    private void UpdateSystemRecommendations()
    {
        var availableBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (availableBytes > 0)
            _totalRamMb = (int)Math.Clamp(availableBytes / 1024 / 1024, 4096, int.MaxValue);

        var totalRamGb = _totalRamMb / 1024d;
        var recommendedGb = GetRecommendedRamMb() / 1024d;
        var maximumGb = GetSafeRamMaximumMb() / 1024d;

        SystemInfoText.Text = $"Windows x64 · {Environment.ProcessorCount} CPU threads · {totalRamGb:0.#} GB RAM";
        PerformanceSystemText.Text = $"Windows x64\n{Environment.ProcessorCount} مسارات تنفيذ للمعالج\n{totalRamGb:0.#} GB ذاكرة مكتشفة";
        RecommendedRamText.Text = $"الموصى به: {recommendedGb:0.#} GB · الحد الآمن: {maximumGb:0.#} GB";
        RamHintText.Text = $"المقترح {recommendedGb:0.#} GB · لا تتجاوز {maximumGb:0.#} GB";
    }

    private MinecraftLauncher CreateMinecraftLauncher()
    {
        if (_activeProfile is null)
            throw new InvalidOperationException("No active profile selected.");

        EnsureProfileDirectory(_activeProfile);
        var path = new MinecraftPath(_activeProfile.GameDirectory);
        return new MinecraftLauncher(path);
    }

    private void AttachProgressEvents(MinecraftLauncher launcher)
    {
        launcher.FileProgressChanged += (_, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                ProgressMessage.Text = $"{args.EventType}: {args.Name}";
            });
        };

        launcher.ByteProgressChanged += (_, args) =>
        {
            if (args.TotalBytes <= 0)
                return;

            var percent = Math.Clamp(
                (double)args.ProgressedBytes / args.TotalBytes * 100d,
                0d, 100d);

            Dispatcher.Invoke(() =>
            {
                InstallProgress.Value = percent;
                ProgressPercentText.Text = $"{percent:0}%";
            });
        };
    }

    private string GetSelectedVersion()
    {
        var selected = VersionCombo.SelectedItem as string;
        return (string.IsNullOrWhiteSpace(selected) ? VersionCombo.Text : selected)?.Trim() ?? "";
    }

    private void OpenGameFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_activeProfile is null)
            return;

        EnsureProfileDirectory(_activeProfile);
        OpenInExplorer(_activeProfile.GameDirectory);
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_logFile)!);
        OpenInExplorer(Path.GetDirectoryName(_logFile)!);
    }

    private static void OpenInExplorer(string path)
    {
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);

        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"")
        {
            UseShellExecute = true
        });
    }

    private void SetBusy(bool value)
    {
        _busy = value;
        LoginButton.IsEnabled = !value;
        LoginSavedButton.IsEnabled = !value && SavedAccountsCombo.Items.Count > 0;
        SavedAccountsCombo.IsEnabled = !value;
        PlayButton.IsEnabled = !value && _session is not null;
        RefreshSkinButton.IsEnabled = !value && _session is not null;
        ModProjectTypeCombo.IsEnabled = !value;
        ThemeCombo.IsEnabled = !value;
        AccentCombo.IsEnabled = !value;
        InstallButton.IsEnabled = !value;
        ModSearchButton.IsEnabled = !value;
        InstallModButton.IsEnabled = !value && ModsList.SelectedItem is ModrinthProject && _activeProfile is not null &&
            (GetSelectedProjectType() != "mod" || string.Equals(_activeProfile.Loader, "Fabric", StringComparison.OrdinalIgnoreCase));
        InstalledModsList.IsEnabled = !value;
        ToggleInstalledModButton.IsEnabled = !value && InstalledModsList.SelectedItem is InstalledModEntry;
        RemoveInstalledModButton.IsEnabled = !value && InstalledModsList.SelectedItem is InstalledModEntry;
        InstallPerformancePresetButton.IsEnabled = !value;
        RunDiagnosticsButton.IsEnabled = !value;
        RepairButton.IsEnabled = !value;
        ProfileCombo.IsEnabled = !value;
        VersionCombo.IsEnabled = !value;
        RamCombo.IsEnabled = !value;
        NewProfileNameBox.IsEnabled = !value;
        ModsList.IsEnabled = !value;
        ModSearchBox.IsEnabled = !value;
    }

    private void Appearance_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingAppearance)
            return;

        _settings.Accent = (AccentCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Orange";
        _settings.Theme = (ThemeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Dark";
        ApplyAppearance(loadControls: false);
        SaveAppearance();
    }

    private void ResetAppearance_Click(object sender, RoutedEventArgs e)
    {
        _settings = new LauncherSettings();
        ApplyAppearance(loadControls: true);
        SaveAppearance();
        AppearanceStatusText.Text = "تمت إعادة ألوان KOKI إلى الوضع الافتراضي.";
    }

    private void SaveAppearance()
    {
        try
        {
            LauncherSettingsStore.Save(_settingsFile, _settings);
            AppearanceStatusText.Text = $"تم حفظ المظهر: {_settings.Theme} / {_settings.Accent}.";
        }
        catch (Exception ex)
        {
            AppearanceStatusText.Text = "تعذر حفظ إعدادات المظهر.";
            WriteException("Saving launcher appearance failed", ex);
        }
    }

    private void ApplyAppearance(bool loadControls)
    {
        _loadingAppearance = true;
        var accent = _settings.Accent switch
        {
            "Blue" => Color.FromRgb(63, 140, 255),
            "Purple" => Color.FromRgb(177, 105, 255),
            "Green" => Color.FromRgb(46, 190, 125),
            _ => Color.FromRgb(255, 122, 26)
        };

        var isLight = string.Equals(_settings.Theme, "Light", StringComparison.OrdinalIgnoreCase);
        App.Current.Resources["KokiOrange"] = new SolidColorBrush(accent);
        App.Current.Resources["KokiBackground"] = new SolidColorBrush(
            isLight ? Color.FromRgb(239, 241, 246) : Color.FromRgb(11, 11, 14));
        App.Current.Resources["KokiPanel"] = new SolidColorBrush(
            isLight ? Color.FromRgb(255, 255, 255) : Color.FromRgb(21, 21, 26));
        App.Current.Resources["KokiText"] = new SolidColorBrush(
            isLight ? Color.FromRgb(30, 32, 38) : Color.FromRgb(247, 243, 237));
        App.Current.Resources["KokiMuted"] = new SolidColorBrush(
            isLight ? Color.FromRgb(102, 108, 120) : Color.FromRgb(167, 161, 154));

        if (loadControls)
        {
            AccentCombo.SelectedIndex = _settings.Accent switch
            {
                "Blue" => 1,
                "Purple" => 2,
                "Green" => 3,
                _ => 0
            };
            ThemeCombo.SelectedIndex = isLight ? 1 : 0;
        }
        _loadingAppearance = false;
    }

    private void SaveProfiles()
    {
        try
        {
            ProfileStore.Save(_profilesFile, _profiles);
        }
        catch (Exception ex)
        {
            WriteException("Saving profiles failed", ex);
        }
    }

    private void WriteLog(string message)
    {
        var line = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {message}";
        File.AppendAllText(_logFile, line + Environment.NewLine);
        RefreshLogPreview();
    }

    private void WriteException(string title, Exception exception)
    {
        WriteLog(title + Environment.NewLine + exception);
    }

    private void RefreshLogPreview()
    {
        if (!File.Exists(_logFile))
        {
            LogPreview.Text = "لا توجد سجلات بعد.";
            return;
        }

        try
        {
            var lines = File.ReadAllLines(_logFile);
            LogPreview.Text = string.Join(Environment.NewLine, lines.TakeLast(8));
            LogPreview.ScrollToEnd();
        }
        catch
        {
            LogPreview.Text = "تعذر قراءة سجل التشخيص.";
        }
    }
}

public sealed class FavoriteServer
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
}

public sealed class InstalledModEntry
{
    public string FullPath { get; set; } = "";
    public string FileName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsEnabled { get; set; }
}

public sealed class LauncherProfile
{
    public string Id { get; set; } = "default";
    public string Name { get; set; } = "Default";
    public string Version { get; set; } = "1.21.11";
    public int RamMb { get; set; } = 4096;
    public string Loader { get; set; } = "Vanilla";
    public string InstalledVersion { get; set; } = "";
    public string GameDirectory { get; set; } = "";
}

internal static class ProfileStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static List<LauncherProfile> Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<List<LauncherProfile>>(File.ReadAllText(path), Options);
                if (loaded is { Count: > 0 })
                    return loaded;
            }
        }
        catch (Exception)
        {
            // Preserve a damaged profile file before creating a safe default.
            try
            {
                if (File.Exists(path))
                {
                    var backup = path + ".corrupt-" + DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss") + ".bak";
                    File.Copy(path, backup, overwrite: false);
                }
            }
            catch
            {
                // Startup continues with a default profile even if backup creation fails.
            }
        }

        var profiles = new List<LauncherProfile>
        {
            new() { Id = "default", Name = "Default", Version = "1.21.11", RamMb = 4096 }
        };
        Save(path, profiles);
        return profiles;
    }

    public static void Save(string path, List<LauncherProfile> profiles)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(profiles, Options));
        File.Move(temp, path, true);
    }
}
