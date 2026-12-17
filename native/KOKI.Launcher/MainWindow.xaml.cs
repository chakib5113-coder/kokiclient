using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.ProcessBuilder;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KOKI.Launcher;

public partial class MainWindow : Window
{
    private const string MinecraftVersion = "1.21.11";
    private readonly string _dataDirectory;
    private readonly string _gameDirectory;
    private readonly string _logFile;
    private JELoginHandler? _loginHandler;
    private MSession? _session;
    private bool _busy;
    private int _maximumRamMb = 4096;

    public MainWindow()
    {
        InitializeComponent();

        _dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KOKI Launcher");
        _gameDirectory = Path.Combine(_dataDirectory, "game");
        _logFile = Path.Combine(_dataDirectory, "logs", "native-launcher.log");
        Directory.CreateDirectory(Path.GetDirectoryName(_logFile)!);
        Directory.CreateDirectory(_gameDirectory);
        WriteLog("KOKI Native preview started.");
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;

        SetBusy(true);
        StatusText.Text = "يتم فتح تسجيل دخول Microsoft الرسمي...";
        ProgressMessage.Text = "أكمل خطوات تسجيل الدخول في نافذة Microsoft.";

        try
        {
            _loginHandler ??= new JELoginHandlerBuilder().Build();
            var account = _loginHandler.AccountManager.NewAccount();
            _session = await _loginHandler.AuthenticateInteractively(account);

            PlayerText.Text = _session.Username;
            StatusText.Text = "تم تسجيل الدخول. يمكنك تجربة تشغيل Minecraft.";
            ProgressMessage.Text = "الحساب جاهز.";
            WriteLog($"Microsoft sign-in completed for {_session.Username}.");
        }
        catch (Exception ex)
        {
            _session = null;
            StatusText.Text = "تعذر تسجيل الدخول. راجع سجل التشخيص.";
            ProgressMessage.Text = ex.Message;
            WriteException("Microsoft sign-in failed", ex);
            MessageBox.Show(
                "لم يكتمل تسجيل الدخول. تأكد من اتصال الإنترنت وأن حساب Microsoft يملك Minecraft: Java Edition.\n\n" + ex.Message,
                "KOKI CLIENT — تسجيل الدخول",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;

        if (_session is null)
        {
            StatusText.Text = "سجّل الدخول أولاً.";
            return;
        }

        SetBusy(true);
        InstallProgress.Value = 0;
        ProgressPercentText.Text = "0%";
        StatusText.Text = "يتم تجهيز Minecraft...";
        ProgressMessage.Text = "قد يستغرق التحميل الأول وقتاً حسب سرعة الإنترنت.";

        try
        {
            var minecraftPath = new MinecraftPath(_gameDirectory);
            var launcher = new MinecraftLauncher(minecraftPath);

            launcher.FileProgressChanged += (_, args) =>
            {
                Dispatcher.Invoke(() =>
                    ProgressMessage.Text = $"{args.EventType}: {args.Name}");
            };

            launcher.ByteProgressChanged += (_, args) =>
            {
                if (args.TotalBytes <= 0)
                    return;

                var percent = Math.Clamp((double)args.ProgressedBytes / args.TotalBytes * 100d, 0d, 100d);
                Dispatcher.Invoke(() =>
                {
                    InstallProgress.Value = percent;
                    ProgressPercentText.Text = $"{percent:0}%";
                });
            };

            WriteLog($"Starting Minecraft {MinecraftVersion}; RAM={_maximumRamMb} MB.");
            var launchOptions = new MLaunchOption
            {
                Session = _session,
                MaximumRamMb = _maximumRamMb
            };

            var process = await launcher.InstallAndBuildProcessAsync(MinecraftVersion, launchOptions);
            process.Start();

            InstallProgress.Value = 100;
            ProgressPercentText.Text = "100%";
            StatusText.Text = "تم تشغيل Minecraft.";
            ProgressMessage.Text = "اللعبة تعمل في نافذتها الخاصة.";
            WriteLog("Minecraft process started.");
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذر تشغيل Minecraft. راجع سجل التشخيص.";
            ProgressMessage.Text = ex.Message;
            WriteException("Minecraft launch failed", ex);
            MessageBox.Show(
                "تعذر تثبيت أو تشغيل Minecraft 1.21.11. قد تحتاج هذه النسخة من محرك .NET إلى اختبار توافق إضافي. أرسل سجل native-launcher.log للدعم.\n\n" + ex.Message,
                "KOKI CLIENT — خطأ التشغيل",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RamCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RamValueText is null)
            return;

        if (RamCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag?.ToString(), out var value))
        {
            _maximumRamMb = value;
            RamValueText.Text = item.Content?.ToString() ?? "4 GB";
        }
    }

    private void SetBusy(bool value)
    {
        _busy = value;
        LoginButton.IsEnabled = !value && _session is null;
        PlayButton.IsEnabled = !value && _session is not null;
        Mouse.OverrideCursor = value ? System.Windows.Input.Cursors.Wait : null;
    }

    private void WriteLog(string message)
    {
        var line = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {message}";
        File.AppendAllText(_logFile, line + Environment.NewLine);
    }

    private void WriteException(string title, Exception exception)
    {
        WriteLog(title + Environment.NewLine + exception);
    }
}
