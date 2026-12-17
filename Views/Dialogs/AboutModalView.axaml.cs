using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace MultiShell.Views.Dialogs;

public partial class AboutModalView : UserControl
{
    public event EventHandler? CloseRequested;

    public AboutModalView()
    {
        InitializeComponent();

        if (OkAboutModalButton != null)
        {
            OkAboutModalButton.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        if (AboutModalOverlay != null)
        {
            AboutModalOverlay.PointerPressed += (_, e) =>
            {
                if (e.Source == AboutModalOverlay)
                {
                    CloseRequested?.Invoke(this, EventArgs.Empty);
                }
            };
        }

        PropertyChanged += (_, args) =>
        {
            if (args.Property == IsVisibleProperty && IsVisible)
            {
                Dispatcher.UIThread.Post(() => OkAboutModalButton?.Focus(), DispatcherPriority.Input);
            }
        };
    }

    public void FocusDefaultButton() => OkAboutModalButton?.Focus();
}
