using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views;
using Xunit;

namespace MultiShell.Tests;

[Collection("HeadlessUI")]
public class MainWindowTabDropAndRenameTests
{
    [Fact]
    public async Task OnTerminalDragOver_And_OnTabBarDragOver_WithActiveTabDrag_SetMoveEffect()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var coordinator = new WindowCoordinatorService();
            var processService = new StubShellProcessService();
            var persistenceService = new StubPersistenceService();
            using var sourceVm = new MainViewModel(
                processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService(), windowCoordinator: coordinator);
            using var targetVm = new MainViewModel(
                processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService(), windowCoordinator: coordinator);
            await sourceVm.InitializeWorkspaceAsync();
            await targetVm.InitializeWorkspaceAsync();

            var window = new MainWindow { DataContext = targetVm };
            var previousDrag = WindowCoordinatorService.CurrentTabDrag;
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                WindowCoordinatorService.CurrentTabDrag = new TabDragTransfer(sourceVm, sourceVm.Tabs[0]);

                var terminalArgs = CreateDragEventArgs(DragDrop.DragOverEvent, window);
                window.OnTerminalDragOver(window, terminalArgs);
                Assert.True(terminalArgs.Handled);
                Assert.Equal(DragDropEffects.Move, terminalArgs.DragEffects);

                var tabBarArgs = CreateDragEventArgs(DragDrop.DragOverEvent, window);
                window.OnTabBarDragOver(window, tabBarArgs);
                Assert.True(tabBarArgs.Handled);
                Assert.Equal(DragDropEffects.Move, tabBarArgs.DragEffects);
            }
            finally
            {
                WindowCoordinatorService.CurrentTabDrag = previousDrag;
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    public async Task OnTerminalDrop_WithActiveTabDrag_TransfersTabBetweenWindows()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var coordinator = new WindowCoordinatorService();
            var processService = new StubShellProcessService();
            var persistenceService = new StubPersistenceService();
            using var sourceVm = new MainViewModel(
                processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService(), windowCoordinator: coordinator);
            using var targetVm = new MainViewModel(
                processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService(), windowCoordinator: coordinator);
            await sourceVm.InitializeWorkspaceAsync();
            await targetVm.InitializeWorkspaceAsync();
            sourceVm.AddNewTab();

            coordinator.RegisterWindow(sourceVm, isPrimary: true);
            coordinator.RegisterWindow(targetVm, isPrimary: false);

            var tabToMove = sourceVm.Tabs[1];
            var window = new MainWindow { DataContext = targetVm };
            var previousDrag = WindowCoordinatorService.CurrentTabDrag;
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                WindowCoordinatorService.CurrentTabDrag = new TabDragTransfer(sourceVm, tabToMove);

                var dropArgs = CreateDragEventArgs(DragDrop.DropEvent, window);
                window.OnTerminalDrop(window, dropArgs);

                Assert.True(dropArgs.Handled);
                Assert.Equal(DragDropEffects.Move, dropArgs.DragEffects);
                Assert.DoesNotContain(tabToMove, sourceVm.Tabs);
                Assert.Contains(tabToMove, targetVm.Tabs);
            }
            finally
            {
                WindowCoordinatorService.CurrentTabDrag = previousDrag;
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    public async Task InlineRename_StartCommitAndCancel_ManageStateCleanly()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var processService = new StubShellProcessService();
            var persistenceService = new StubPersistenceService();
            using var vm = new MainViewModel(
                processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService());
            await vm.InitializeWorkspaceAsync();

            var window = new MainWindow { DataContext = vm };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var tab = vm.Tabs[0];
                tab.StartRenaming();
                Assert.True(tab.IsRenaming);

                tab.RenameBuffer = "Custom Name";
                tab.CommitRenaming();
                Assert.False(tab.IsRenaming);
                Assert.Equal("Custom Name", tab.CustomTitle);

                tab.StartRenaming();
                tab.RenameBuffer = "Discarded Name";
                tab.CancelRenaming();
                Assert.False(tab.IsRenaming);
                Assert.Equal("Custom Name", tab.CustomTitle);

                window.AttachTabRenameListeners(vm);
                window.DetachTabRenameListeners(vm);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    private static DragEventArgs CreateDragEventArgs(Avalonia.Interactivity.RoutedEvent<DragEventArgs> routedEvent, Avalonia.Interactivity.Interactive relativeTo)
    {
        var dataTransfer = new DataTransfer();
        return new DragEventArgs(
            routedEvent,
            dataTransfer,
            relativeTo,
            new Point(10, 10),
            KeyModifiers.None);
    }

    internal sealed class StubShellProcessService : IShellProcessService
    {
        public IShellSession CreateSession(string title, string? workingDirectory = null, ShellType shellType = ShellType.PowerShell, string? customExecutable = null, string? customArguments = null)
            => new StubShellSession(title, workingDirectory, shellType);

        public IShellSession CreatePowerShellSession(string title, string? workingDirectory = null)
            => new StubShellSession(title, workingDirectory, ShellType.PowerShell);
    }

    private sealed class StubShellSession(string title, string? workingDirectory, ShellType shellType) : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title { get; } = title;
        public string? WorkingDirectory { get; } = workingDirectory ?? Environment.CurrentDirectory;
        public ShellType ShellType { get; } = shellType;
        public string? CustomExecutable => null;
        public string? CustomArguments => null;
        public bool IsRunning { get; private set; }
        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<int>? Exited { add { } remove { } }
        public event Action<string>? WorkingDirectoryChanged { add { } remove { } }
        public event Action<string>? CommandExecuted { add { } remove { } }
        public event Action<int>? CommandCompleted { add { } remove { } }
        public void Start() => IsRunning = true;
        public void Send(byte[] input) { }
        public void Resize(int cols, int rows) { }
        public void Dispose() => IsRunning = false;
    }

    internal sealed class StubPersistenceService : ITabStatePersistenceService
    {
        public Task SaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WorkspaceState?> LoadStateAsync(CancellationToken cancellationToken = default) => Task.FromResult<WorkspaceState?>(new WorkspaceState([], 0));
    }
}
