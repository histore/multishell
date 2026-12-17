using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views;

namespace MultiShell;

public partial class App : Application
{
    public static ISingleInstanceService? SingleInstance { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            InitializeDesktopApplication(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void InitializeDesktopApplication(IClassicDesktopStyleApplicationLifetime desktop)
    {
        // Composition root: register Avalonia platform adapters for ViewModels
        UiServiceDefaults.DispatcherService = AvaloniaDispatcherService.Instance;
        UiServiceDefaults.TerminalModelFactory = AvaloniaTerminalModelFactory.Instance;

        var resolver = new StartupPathResolver();
        var initialDir = resolver.ResolveFromArgs(desktop.Args);

        var coordinator = WindowCoordinatorService.Instance;
        var detachCoordinator = WireWindowCoordinator(desktop, coordinator);

        var vm = new MainViewModel(
            windowCoordinator: coordinator,
            initialDirectory: initialDir,
            dispatcherService: AvaloniaDispatcherService.Instance,
            terminalModelFactory: AvaloniaTerminalModelFactory.Instance);
        coordinator.RegisterWindow(vm, isPrimary: true);

        var window = new MainWindow { DataContext = vm };
        desktop.MainWindow = window;
        desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnLastWindowClose;

        desktop.Exit += (_, _) =>
        {
            detachCoordinator();
            vm.Dispose();
        };
        window.Closed += (_, _) => vm.Dispose();
        WireSingleInstance(window, vm);
    }

    private static System.Action WireWindowCoordinator(IClassicDesktopStyleApplicationLifetime desktop, WindowCoordinatorService coordinator)
    {
        System.EventHandler<WindowOpenRequestedEventArgs> onOpenRequested = (_, args) =>
        {
            Dispatcher.UIThread.Post(() => OpenSatelliteWindow(args));
        };

        System.EventHandler<WindowCloseRequestedEventArgs> onCloseRequested = (_, args) =>
        {
            Dispatcher.UIThread.Post(() => CloseCoordinatedWindow(desktop, args.ViewModel));
        };

        System.EventHandler onShutdownRequested = (_, _) =>
        {
            Dispatcher.UIThread.Post(() => desktop.Shutdown());
        };

        coordinator.WindowOpenRequested += onOpenRequested;
        coordinator.WindowCloseRequested += onCloseRequested;
        coordinator.ApplicationShutdownRequested += onShutdownRequested;

        return () =>
        {
            coordinator.WindowOpenRequested -= onOpenRequested;
            coordinator.WindowCloseRequested -= onCloseRequested;
            coordinator.ApplicationShutdownRequested -= onShutdownRequested;
        };
    }

    private static void OpenSatelliteWindow(WindowOpenRequestedEventArgs args)
    {
        var satelliteWindow = new MainWindow { DataContext = args.ViewModel };
        if (args.ScreenX.HasValue && args.ScreenY.HasValue)
        {
            satelliteWindow.Position = new PixelPoint((int)args.ScreenX.Value, (int)args.ScreenY.Value);
        }
        satelliteWindow.Show();
    }

    private static void CloseCoordinatedWindow(IClassicDesktopStyleApplicationLifetime desktop, ICoordinatedWindow viewModel)
    {
        foreach (var openWindow in desktop.Windows)
        {
            if (openWindow.DataContext != viewModel) continue;
            openWindow.Close();
            break;
        }
    }

    private static void WireSingleInstance(MainWindow window, MainViewModel vm)
    {
        var singleInstance = SingleInstance;
        if (singleInstance == null) return;

        void OnDirectoryOpenRequested(string? path)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (vm.IsDisposed) return;
                window.BringToForeground();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    vm.AddNewTabWithDirectory(path, vm.DefaultShellType);
                }
            });
        }

        singleInstance.DirectoryOpenRequested += OnDirectoryOpenRequested;
        window.Closed += (_, _) => singleInstance.DirectoryOpenRequested -= OnDirectoryOpenRequested;
    }
}