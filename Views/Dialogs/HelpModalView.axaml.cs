using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace MultiShell.Views.Dialogs;

public partial class HelpModalView : UserControl
{
    public event EventHandler? CloseRequested;

    public HelpModalView()
    {
        InitializeComponent();

        if (CloseHelpModalButton != null)
        {
            CloseHelpModalButton.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        if (OkHelpModalButton != null)
        {
            OkHelpModalButton.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        if (HelpModalOverlay != null)
        {
            HelpModalOverlay.PointerPressed += (_, e) =>
            {
                if (e.Source == HelpModalOverlay)
                {
                    CloseRequested?.Invoke(this, EventArgs.Empty);
                }
            };
        }

        PropertyChanged += (_, args) =>
        {
            if (args.Property == IsVisibleProperty && IsVisible)
            {
                Dispatcher.UIThread.Post(() => OkHelpModalButton?.Focus(), DispatcherPriority.Input);
            }
        };
    }

    public void FocusDefaultButton() => OkHelpModalButton?.Focus();
}
