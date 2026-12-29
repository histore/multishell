using System;
using System.ComponentModel;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MultiShell.Services;
using MultiShell.ViewModels;
using SvcSystems.UI.Terminal;

namespace MultiShell.Views;

public partial class TerminalPaneView : UserControl
{
    private PropertyChangedEventHandler? _propChangedHandler;
    private TerminalPaneViewModel? _currentVm;
    private Border? _miniHeader;
    private Border? _searchOverlay;
    private TextBox? _searchInputBox;
    internal Border? _hoverLinkBorder;

    public TerminalPaneView()
    {
        InitializeComponent();
        _miniHeader = this.FindControl<Border>("MiniHeader");
        _searchOverlay = this.FindControl<Border>("SearchOverlay");
        _searchInputBox = this.FindControl<TextBox>("SearchInputBox");
        _searchInputBox?.AddHandler(InputElement.KeyDownEvent, OnSearchInputBoxKeyDown, RoutingStrategies.Tunnel);

        ConfigureOverlayScrollBar();

        Loaded += (_, _) =>
        {
            ConfigureOverlayScrollBar();
            Dispatcher.UIThread.Post(() =>
            {
                if (DataContext is TerminalPaneViewModel vm)
                {
                    if (vm.TerminalModel.Cols > 0 && vm.TerminalModel.Rows > 0)
                    {
                        vm.Resize(vm.TerminalModel.Cols, vm.TerminalModel.Rows);
                    }
                    if (vm.IsActive && !vm.IsSearchOpen && CanAutoFocusTerminal())
                    {
                        Terminal.Focus();
                    }
                }
            });
        };

        Terminal.SizeChanged += (_, _) =>
        {
            ConfigureOverlayScrollBar();
            if (DataContext is TerminalPaneViewModel vm && vm.TerminalModel.Cols > 0 && vm.TerminalModel.Rows > 0)
            {
                vm.Resize(vm.TerminalModel.Cols, vm.TerminalModel.Rows);
            }
        };

        PointerEntered += (_, _) =>
        {
            if (_miniHeader != null)
            {
                _miniHeader.Opacity = 1.0;
            }
        };

        PointerExited += (_, _) =>
        {
            if (_miniHeader != null)
            {
                _miniHeader.Opacity = 0.0;
            }
        };

        PointerPressed += (_, e) =>
        {
            bool insideSearchOverlay = IsInsideSearchOverlay(e.Source);
            if (DataContext is TerminalPaneViewModel vm)
            {
                vm.Focus(focusTerminal: !insideSearchOverlay);
            }

            if (!insideSearchOverlay)
            {
                Terminal.Focus();
            }
        };

        GotFocus += (_, e) =>
        {
            if (DataContext is TerminalPaneViewModel vm)
            {
                if (!vm.IsActive)
                {
                    vm.Focus(focusTerminal: !IsInsideSearchOverlay(e.Source) && !vm.IsSearchOpen);
                }

                if (!vm.IsSearchOpen && !IsInsideSearchOverlay(e.Source) && !ReferenceEquals(e.Source, Terminal))
                {
                    Terminal.Focus();
                }
            }
        };

        Terminal.AddHandler(InputElement.KeyDownEvent, OnTerminalKeyDown, RoutingStrategies.Tunnel);
        Terminal.AddHandler(InputElement.KeyUpEvent, OnTerminalKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        Terminal.LostFocus += (_, _) => ResetAltGrState();
        Terminal.AddHandler(InputElement.PointerWheelChangedEvent, OnTerminalPointerWheelChanged, RoutingStrategies.Tunnel);
        Terminal.AddHandler(InputElement.PointerMovedEvent, OnTerminalPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        Terminal.AddHandler(InputElement.PointerPressedEvent, OnTerminalPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Terminal.PointerExited += (_, _) =>
        {
            HideLinkHighlight();
            Terminal.Cursor = Cursor.Default;
        };
        DataContextChanged += OnDataContextChanged;
    }

    private bool CanAutoFocusTerminal()
        => TopLevel.GetTopLevel(this) is not MainWindow mainWindow || mainWindow.CanFocusActiveTerminal();

    public void FocusTerminal()
    {
        if (DataContext is TerminalPaneViewModel vm && vm.IsSearchOpen)
        {
            _searchInputBox?.Focus();
            return;
        }
        Terminal.Focus();
    }

    private void ConfigureOverlayScrollBar()
    {
        try
        {
            Avalonia.Controls.Primitives.ScrollBar? scrollBar = null;
            foreach (var child in Terminal.Children)
            {
                if (child is Avalonia.Controls.Primitives.ScrollBar sb)
                {
                    scrollBar = sb;
                    break;
                }
            }

            if (scrollBar != null)
            {
                Grid.SetColumn(scrollBar, 0);
                scrollBar.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
                scrollBar.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
                scrollBar.Margin = new Thickness(0, 0, 1, 0);
                scrollBar.Width = 8;
            }

            if (Terminal.ColumnDefinitions.Count > 1)
            {
                Terminal.ColumnDefinitions[1].Width = new GridLength(0);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or System.Reflection.TargetInvocationException)
        {
            System.Diagnostics.Debug.WriteLine($"[TerminalPaneView.ConfigureOverlayScrollBar] Scrollbar layout customization skipped: {ex.Message}");
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachViewModel();

        if (DataContext is TerminalPaneViewModel vm)
        {
            AttachViewModel(vm);
        }
        else
        {
            Terminal.Model = null;
        }
    }

    private void DetachViewModel()
    {
        if (_currentVm != null)
        {
            if (_propChangedHandler != null)
            {
                _currentVm.PropertyChanged -= _propChangedHandler;
                _propChangedHandler = null;
            }
            _currentVm.FocusSearchBoxRequested -= OnFocusSearchBoxRequested;
            _currentVm.FocusTerminalRequested -= OnFocusTerminalRequested;
            _currentVm = null;
        }
    }

    private void AttachViewModel(TerminalPaneViewModel vm)
    {
        if (ReferenceEquals(_currentVm, vm) && ReferenceEquals(Terminal.Model, vm.TerminalModel.NativeModel))
        {
            return;
        }

        DetachViewModel();

        _currentVm = vm;
        _currentVm.FocusSearchBoxRequested += OnFocusSearchBoxRequested;
        _currentVm.FocusTerminalRequested += OnFocusTerminalRequested;
        Terminal.Model = vm.TerminalModel.NativeModel as SvcSystems.UI.Terminal.TerminalControlModel;
        ApplyTerminalTheme(vm.IsDarkTerminalTheme, vm);

        _propChangedHandler = (_, args) =>
        {
            if (args.PropertyName == nameof(TerminalPaneViewModel.IsDarkTerminalTheme) ||
                args.PropertyName == nameof(TerminalPaneViewModel.TerminalBackgroundBrush) ||
                args.PropertyName == nameof(TerminalPaneViewModel.TerminalCaretBrush))
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!ReferenceEquals(_currentVm, vm)) return;
                    ApplyTerminalTheme(vm.IsDarkTerminalTheme, vm);
                });
            }
            else if (args.PropertyName == nameof(TerminalPaneViewModel.TerminalFontSize) ||
                     args.PropertyName == nameof(TerminalPaneViewModel.TerminalFontFamily))
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!ReferenceEquals(_currentVm, vm)) return;
                    Terminal.FontSize = vm.TerminalFontSize;
                    Terminal.FontFamily = FontFamily.Parse(vm.TerminalFontFamily);
                    ApplyTerminalTheme(vm.IsDarkTerminalTheme, vm);
                });
            }
            else if (args.PropertyName == nameof(TerminalPaneViewModel.IsActive) && vm.IsActive && !vm.IsSearchOpen)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!ReferenceEquals(_currentVm, vm) || !vm.IsActive || vm.IsSearchOpen || !CanAutoFocusTerminal()) return;
                    Terminal.Focus();
                });
            }
        };

        vm.PropertyChanged += _propChangedHandler;
        vm.StartSession();
        if (vm.IsActive && !vm.IsSearchOpen)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(_currentVm, vm) && vm.IsActive && !vm.IsSearchOpen && CanAutoFocusTerminal())
                {
                    Terminal.Focus();
                }
            });
        }
    }

    [System.Diagnostics.CodeAnalysis.DynamicDependency(
        System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicFields |
        System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicMethods,
        typeof(TerminalControl))]
    private void ApplyTerminalTheme(bool isDark, TerminalPaneViewModel vm)
    {
        var palette = ThemeService.GetTerminalPalette(isDark);

        if (TerminalScope != null)
        {
            TerminalScope.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        Terminal.Background = palette[0];
        Terminal.CaretBrush = SolidColorBrush.Parse(vm.TerminalCaretBrush);
        Terminal.SelectionBrush = isDark
            ? new SolidColorBrush(Color.FromArgb(120, 122, 162, 247))
            : new SolidColorBrush(Color.FromArgb(120, 25, 118, 210));

        for (var i = 0; i < palette.Count; i++)
        {
            var key = $"SvcSystems.UI.TerminalColor{i}";
            Terminal.Resources[key] = palette[i];
            if (TerminalScope != null)
            {
                TerminalScope.Resources[key] = palette[i];
            }
        }

        try
        {
            var fallbackField = typeof(TerminalControl).GetField("FallbackXtermPalette", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (fallbackField?.GetValue(null) is Brush[] fallbackArray)
            {
                for (var i = 0; i < palette.Count && i < fallbackArray.Length; i++)
                {
                    if (fallbackArray[i] is not ISolidColorBrush existing || existing.Color != palette[i].Color)
                    {
                        fallbackArray[i] = new SolidColorBrush(palette[i].Color);
                    }
                }
            }

            var clearCacheMethod = typeof(TerminalControl).GetMethod("ClearFormattedTextCache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (clearCacheMethod != null)
            {
                clearCacheMethod.Invoke(Terminal, null);
            }
            else
            {
                var cacheField = typeof(TerminalControl).GetField("_formattedTextCache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (cacheField?.GetValue(Terminal) is System.Collections.IDictionary cache)
                {
                    cache.Clear();
                }
            }
        }
        catch (Exception ex) when (ex is System.Reflection.TargetInvocationException or FieldAccessException or MethodAccessException or InvalidOperationException or ArgumentException)
        {
            System.Diagnostics.Debug.WriteLine($"[TerminalPaneView.ApplyTerminalTheme] Palette/cache reflection failed: {ex.Message}");
        }

        Terminal.InvalidateVisual();
        foreach (var child in Terminal.Children)
        {
            child.InvalidateVisual();
        }

        try
        {
            var surfaceField = typeof(TerminalControl).GetField("_surface", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (surfaceField?.GetValue(Terminal) is Control surface)
            {
                surface.InvalidateVisual();
            }
        }
        catch (Exception ex) when (ex is System.Reflection.TargetInvocationException or FieldAccessException or MethodAccessException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"[TerminalPaneView.ApplyTerminalTheme] Surface invalidation reflection failed: {ex.Message}");
        }
    }


    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (DataContext is TerminalPaneViewModel vm)
        {
            if (_currentVm != vm)
            {
                AttachViewModel(vm);
            }
            else if (Terminal.Model == null)
            {
                Terminal.Model = vm.TerminalModel.NativeModel as SvcSystems.UI.Terminal.TerminalControlModel;
                ApplyTerminalTheme(vm.IsDarkTerminalTheme, vm);
            }
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        // Do NOT set Terminal.Model = null here!
        // SplitPaneContainerControl caches and re-parents TerminalPaneView instances during binary-tree splits.
        // Clearing Model on temporary detachment causes blank/empty terminal panes.
    }

    private void OnFocusSearchBoxRequested()
    {
        Dispatcher.UIThread.Post(() =>
        {
            _searchInputBox?.Focus();
            _searchInputBox?.SelectAll();
        });
    }

    private void OnFocusTerminalRequested()
    {
        Dispatcher.UIThread.Post(() => Terminal.Focus());
    }

    private bool IsInsideSearchOverlay(object? source)
    {
        if (_searchOverlay == null || source is not Visual visual) return false;
        Visual? current = visual;
        while (current != null)
        {
            if (ReferenceEquals(current, _searchOverlay)) return true;
            current = current.GetVisualParent();
        }
        return false;
    }

    private void OnSearchInputBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not TerminalPaneViewModel vm) return;

        if (e.Key == Key.Escape)
        {
            vm.CloseSearch();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if ((e.KeyModifiers & KeyModifiers.Shift) != 0) vm.SearchPrevious();
            else vm.SearchNext();
            e.Handled = true;
        }
    }
}
