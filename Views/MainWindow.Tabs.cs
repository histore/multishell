using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MultiShell.Services;
using MultiShell.ViewModels;

namespace MultiShell.Views;

public partial class MainWindow
{
    private readonly IStartupPathResolver _startupPathResolver = new StartupPathResolver();
    private TerminalTabViewModel? _draggedTab;
    private Point _dragStartPos;
    private PointerPressedEventArgs? _lastPointerPressedEvent;
    private bool _isDragging;
    private double _tabWheelAccumulator;
    private DispatcherTimer? _dragScrollTimer;
    private EventHandler? _dragScrollTickHandler;
    private double _dragScrollDelta;

    private static bool IsVisualOrChildOf(Visual? visual, Visual? target)
    {
        if (target == null || visual == null) return false;
        while (visual != null)
        {
            if (visual == target) return true;
            visual = visual.GetVisualParent();
        }
        return false;
    }

    private void StartDragScrollTimer(double delta)
    {
        if (_dragScrollTimer != null && Math.Sign(_dragScrollDelta) == Math.Sign(delta) && _dragScrollTimer.IsEnabled)
        {
            return;
        }

        StopDragScrollTimer();
        _dragScrollDelta = delta;

        bool isInitialTick = true;
        _dragScrollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _dragScrollTickHandler = (_, _) =>
        {
            if (_dragScrollTimer == null) return;

            if (isInitialTick)
            {
                isInitialTick = false;
                _dragScrollTimer.Interval = TimeSpan.FromMilliseconds(320);
            }

            ScrollTabsBy(_dragScrollDelta);

            if (TabsScrollViewer != null)
            {
                var offset = TabsScrollViewer.Offset.X;
                var maxOffset = Math.Max(0, TabsScrollViewer.Extent.Width - TabsScrollViewer.Viewport.Width);
                if ((_dragScrollDelta < 0 && offset <= 0) || (_dragScrollDelta > 0 && offset >= maxOffset))
                {
                    StopDragScrollTimer();
                }
            }
        };
        _dragScrollTimer.Tick += _dragScrollTickHandler;
        _dragScrollTimer.Start();
    }

    private void StopDragScrollTimer()
    {
        if (_dragScrollTimer != null)
        {
            _dragScrollTimer.Stop();
            if (_dragScrollTickHandler != null)
            {
                _dragScrollTimer.Tick -= _dragScrollTickHandler;
                _dragScrollTickHandler = null;
            }
            _dragScrollTimer = null;
        }
    }

    private void OnTabMenuButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button btn && btn.Classes.Contains("tabMenuItemBtn"))
        {
            if (TabListMenuButton?.Flyout is Flyout flyout)
            {
                flyout.Hide();
            }
            ScrollSelectedTabIntoView();
        }
    }

    private void UpdateTabOverflowIndicators()
    {
        if (TabsScrollViewer == null) return;

        var extent = TabsScrollViewer.Extent.Width;
        var viewport = TabsScrollViewer.Viewport.Width;
        var offset = TabsScrollViewer.Offset.X;

        bool hasOverflow = extent > viewport + 1;
        bool canScrollLeft = offset > 1;
        bool canScrollRight = extent - (offset + viewport) > 1;

        if (TabScrollLeftBtn != null)
        {
            TabScrollLeftBtn.IsVisible = hasOverflow;
            TabScrollLeftBtn.IsEnabled = canScrollLeft;
            TabScrollLeftBtn.Opacity = canScrollLeft ? 1.0 : 0.4;
        }

        if (TabScrollRightBtn != null)
        {
            TabScrollRightBtn.IsVisible = hasOverflow;
            TabScrollRightBtn.IsEnabled = canScrollRight;
            TabScrollRightBtn.Opacity = canScrollRight ? 1.0 : 0.4;
        }

        if (LeftEdgeFade != null)
        {
            LeftEdgeFade.IsVisible = canScrollLeft;
        }

        if (RightEdgeFade != null)
        {
            RightEdgeFade.IsVisible = canScrollRight;
        }
    }

    private void ScrollTabsBy(double delta)
    {
        if (TabsScrollViewer == null) return;
        var maxOffset = Math.Max(0, TabsScrollViewer.Extent.Width - TabsScrollViewer.Viewport.Width);
        var newX = Math.Clamp(TabsScrollViewer.Offset.X + delta, 0, maxOffset);
        TabsScrollViewer.Offset = new Vector(newX, TabsScrollViewer.Offset.Y);
        UpdateTabOverflowIndicators();
    }

    private void ScrollSelectedTabIntoView()
    {
        if (TabsScrollViewer == null || TabsItemsControl == null || DataContext is not MainViewModel vm || vm.SelectedTab == null)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            foreach (var container in TabsItemsControl.GetRealizedContainers())
            {
                if (container.DataContext != vm.SelectedTab) continue;
                ScrollTabContainerIntoView(container);
                break;
            }
            UpdateTabOverflowIndicators();
        }, DispatcherPriority.Loaded);
    }

    private void ScrollTabContainerIntoView(Control container)
    {
        if (TabsScrollViewer == null) return;
        var transform = container.TransformToVisual(TabsScrollViewer);
        if (!transform.HasValue) return;

        var rect = new Rect(0, 0, container.Bounds.Width, container.Bounds.Height);
        var boundsInViewer = rect.TransformToAABB(transform.Value);

        if (boundsInViewer.Left < 0)
        {
            var newX = Math.Max(0, TabsScrollViewer.Offset.X + boundsInViewer.Left - 10);
            TabsScrollViewer.Offset = new Vector(newX, TabsScrollViewer.Offset.Y);
        }
        else if (boundsInViewer.Right > TabsScrollViewer.Viewport.Width)
        {
            var maxOffset = Math.Max(0, TabsScrollViewer.Extent.Width - TabsScrollViewer.Viewport.Width);
            var delta = boundsInViewer.Right - TabsScrollViewer.Viewport.Width + 10;
            var newX = Math.Min(maxOffset, TabsScrollViewer.Offset.X + delta);
            TabsScrollViewer.Offset = new Vector(newX, TabsScrollViewer.Offset.Y);
        }
    }

    private void OnTabsPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        var visual = e.Source as Visual;
        if (IsCloseButtonClicked(visual)) return;

        if (point.Properties.IsRightButtonPressed)
        {
            var targetTab = FindTabViewModel(visual);
            if (targetTab != null && DataContext is MainViewModel mainVm && mainVm.SelectedTab != targetTab)
            {
                mainVm.SelectedTab = targetTab;
            }
            return;
        }

        if (!point.Properties.IsLeftButtonPressed) return;

        // If clicking inside the rename text box, let TextBox handle caret/selection
        if (visual is TextBox || visual?.FindAncestorOfType<TextBox>() != null)
        {
            return;
        }

        var tabVm = FindTabViewModel(visual);
        if (tabVm != null)
        {
            if (e.ClickCount == 2)
            {
                _draggedTab = null;
                _isDragging = false;
                tabVm.StartRenaming();
                e.Handled = true;
                return;
            }

            _draggedTab = tabVm;
            _dragStartPos = e.GetPosition(this);
            _lastPointerPressedEvent = e;
            _isDragging = false;
        }
    }

    private async void OnTabsPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_draggedTab == null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _draggedTab = null;
            _lastPointerPressedEvent = null;
            _isDragging = false;
            return;
        }

        var currentPos = e.GetPosition(this);
        var delta = currentPos - _dragStartPos;

        if (!_isDragging && (Math.Abs(delta.X) > 6 || Math.Abs(delta.Y) > 6))
        {
            _isDragging = true;
            var tabToDrag = _draggedTab;
            var pressedEvent = _lastPointerPressedEvent;
            if (tabToDrag != null && pressedEvent != null && DataContext is MainViewModel currentVm)
            {
                try
                {
                    await ExecuteTabDragAsync(tabToDrag, pressedEvent, currentVm);
                }
                catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException or OperationCanceledException or System.Runtime.InteropServices.COMException)
                {
                    System.Diagnostics.Debug.WriteLine($"[MainWindow.Tabs] Tab drag operation failed: {ex.Message}");
                }
            }
        }
    }

    private async Task ExecuteTabDragAsync(TerminalTabViewModel tabToDrag, PointerPressedEventArgs pressedEvent, MainViewModel currentVm)
    {
        _draggedTab = null;
        WindowCoordinatorService.CurrentTabDrag = new TabDragTransfer(currentVm, tabToDrag);
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(tabToDrag.Title));
            var result = await DragDrop.DoDragDropAsync(pressedEvent, data, DragDropEffects.Move);

            // If released outside any window and this window has multiple tabs, tear off into a new window
            if (result == DragDropEffects.None && currentVm.Tabs.Contains(tabToDrag) && currentVm.Tabs.Count > 1)
            {
                await currentVm.WindowCoordinator.UndockTabAsync(currentVm, tabToDrag);
            }
        }
        finally
        {
            WindowCoordinatorService.CurrentTabDrag = null;
            _isDragging = false;
            _lastPointerPressedEvent = null;
            StopDragScrollTimer();
        }
    }

    private void OnTabsPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        StopDragScrollTimer();
        if (!_isDragging && _draggedTab != null && !_draggedTab.IsRenaming)
        {
            FocusActiveTerminal();
        }
        _draggedTab = null;
        _isDragging = false;
    }

    private void OnTabsPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        StopDragScrollTimer();
        _draggedTab = null;
        _isDragging = false;
    }

    private void OnTabsPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (DataContext is not MainViewModel vm || vm.Tabs.Count <= 1) return;

        // Extract wheel movement (Delta.Y for vertical wheel, Delta.X for horizontal wheel/tilt)
        var delta = e.Delta.Y != 0 ? e.Delta.Y : -e.Delta.X;
        if (Math.Abs(delta) < 0.001) return;

        // Reset accumulator if scrolling direction changed
        if ((_tabWheelAccumulator > 0 && delta < 0) || (_tabWheelAccumulator < 0 && delta > 0))
        {
            _tabWheelAccumulator = 0;
        }

        _tabWheelAccumulator += delta;

        // Process discrete notches: each step consumes ~1.0 notch
        while (_tabWheelAccumulator >= 0.90)
        {
            vm.SelectPreviousTab();
            _tabWheelAccumulator -= 1.0;
            if (_tabWheelAccumulator < 0) _tabWheelAccumulator = 0;
        }

        while (_tabWheelAccumulator <= -0.90)
        {
            vm.SelectNextTab();
            _tabWheelAccumulator += 1.0;
            if (_tabWheelAccumulator > 0) _tabWheelAccumulator = 0;
        }

        e.Handled = true;
    }

    private static TerminalTabViewModel? FindTabViewModel(Visual? visual)
    {
        while (visual != null)
        {
            if (visual is Button btn && btn.Classes.Contains("tabBtn") && btn.DataContext is TerminalTabViewModel vm)
            {
                return vm;
            }
            visual = visual.GetVisualParent();
        }
        return null;
    }

    private static bool IsCloseButtonClicked(Visual? visual)
    {
        while (visual != null)
        {
            if (visual is Button btn && (btn.Classes.Contains("tabCloseBtn") || (btn.Content is string s && (s == "✕" || s == "×"))))
            {
                return true;
            }
            if (visual is Button btnTab && btnTab.Classes.Contains("tabBtn"))
            {
                return false;
            }
            visual = visual.GetVisualParent();
        }
        return false;
    }

    internal void OnTabBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        if (!props.IsLeftButtonPressed || e.ClickCount != 2) return;

        var visual = e.Source as Visual;
        if (IsInteractiveTabControl(visual)) return;

        // Ensure double-click is strictly within the scrollable tabs viewport area
        // and not on overflow scroll buttons or docked toolbar action areas (REQ-TAB-022, REQ-TAB-014)
        if (TabsScrollViewer != null && TabsScrollViewer.Bounds.Width > 0 && TabsScrollViewer.Bounds.Height > 0)
        {
            var posInViewer = e.GetPosition(TabsScrollViewer);
            if (posInViewer.X < 0 || posInViewer.Y < 0 ||
                posInViewer.X > TabsScrollViewer.Bounds.Width ||
                posInViewer.Y > TabsScrollViewer.Bounds.Height)
            {
                return;
            }
        }

        if (TabBarContainer != null)
        {
            var posInContainer = e.GetPosition(TabBarContainer);
            if (TabScrollLeftBtn?.IsVisible == true && TabScrollLeftBtn.Bounds.Contains(posInContainer))
            {
                return;
            }
            if (TabScrollRightBtn?.IsVisible == true && TabScrollRightBtn.Bounds.Contains(posInContainer))
            {
                return;
            }
        }

        if (IsVisualOrChildOf(visual, TabScrollLeftBtn) || IsVisualOrChildOf(visual, TabScrollRightBtn))
        {
            return;
        }

        if (DataContext is MainViewModel vm)
        {
            e.Handled = true;
            Dispatcher.UIThread.Post(() => vm.AddNewTabCommand.Execute(null));
        }
    }

    internal static bool IsInteractiveTabControl(Visual? visual)
    {
        int depth = 0;
        var visited = new HashSet<Visual>();
        while (visual != null && depth++ < 50 && visited.Add(visual))
        {
            if (visual is Button)
            {
                return true;
            }
            visual = visual.GetVisualParent() ?? (visual as Avalonia.LogicalTree.ILogical)?.LogicalParent as Visual;
        }
        return false;
    }
}

