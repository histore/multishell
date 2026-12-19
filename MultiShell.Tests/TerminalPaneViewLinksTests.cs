using System;
using System.Diagnostics;
using System.IO;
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
public class TerminalPaneViewLinksTests
{
    [Fact]
    public void OpenTarget_ExecutableWithTrailingSpaceOrDot_OpensWithNotepadInsteadOfShellExecute()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"MultiShell_LinkTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var scriptPath = Path.Combine(tempDir, "sample.bat");
        File.WriteAllText(scriptPath, "@echo off");

        ProcessStartInfo? capturedPsi = null;
        var previousLauncher = LinkDetectionHelper.ProcessLauncher;
        LinkDetectionHelper.ProcessLauncher = psi =>
        {
            capturedPsi = psi;
            return true;
        };

        try
        {
            var opened = LinkDetectionHelper.OpenTarget(scriptPath + ".", tempDir);

            Assert.True(opened);
            Assert.NotNull(capturedPsi);
            Assert.False(capturedPsi!.UseShellExecute);
            Assert.EndsWith("notepad.exe", capturedPsi.FileName, StringComparison.OrdinalIgnoreCase);
            Assert.Single(capturedPsi.ArgumentList);
        }
        finally
        {
            LinkDetectionHelper.ProcessLauncher = previousLauncher;
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ShowLinkHighlight_ClampsNegativeDimensions_AndPointerMovedWithoutCtrlHidesBorder()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var processService = new MainWindowTabDropAndRenameTests.StubShellProcessService();
            var persistenceService = new MainWindowTabDropAndRenameTests.StubPersistenceService();
            using var mainVm = new MainViewModel(
                processService,
                persistenceService,
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService());
            await mainVm.InitializeWorkspaceAsync();

            var paneVm = mainVm.SelectedTab!.ActivePane;
            Assert.NotNull(paneVm);

            var paneView = new TerminalPaneView
            {
                DataContext = paneVm,
                Width = 800,
                Height = 600
            };
            var window = new Window { Width = 800, Height = 600, Content = paneView };

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var hoverBorder = paneView.FindControl<Border>("HoverLinkBorder");
                var terminal = paneView.FindControl<SvcSystems.UI.Terminal.TerminalControl>("Terminal");
                Assert.NotNull(hoverBorder);
                Assert.NotNull(terminal);

                paneView.ShowLinkHighlight(12, 24, -5, -10);
                Assert.True(hoverBorder.IsVisible);
                Assert.Equal(12, Canvas.GetLeft(hoverBorder));
                Assert.Equal(24, Canvas.GetTop(hoverBorder));
                Assert.Equal(0, hoverBorder.Width);
                Assert.Equal(0, hoverBorder.Height);

                var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
                var moveWithoutCtrl = new PointerEventArgs(
                    InputElement.PointerMovedEvent,
                    terminal,
                    pointer,
                    terminal,
                    new Point(10, 10),
                    (ulong)Environment.TickCount64,
                    new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other),
                    KeyModifiers.None);

                terminal.RaiseEvent(moveWithoutCtrl);
                Dispatcher.UIThread.RunJobs();

                Assert.False(hoverBorder.IsVisible);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }
}
