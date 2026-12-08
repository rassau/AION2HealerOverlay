using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Media;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// A frame's own opacity from the settings' Visuals, and its size for a frame that doesn't see to that itself (scale);
// followed as their sliders move.
internal static class FrameLook
{
    public static void Attach(Window window, SettingsFlyoutViewModel settings, Func<SettingsFlyoutViewModel, int> opacity,
        Func<SettingsFlyoutViewModel, int>? scale = null, UiScaleService? uiScale = null)
    {
        if (scale is not null)
            uiScale?.RegisterWindow(window, () => scale(settings));
        // The content as shown, i.e. inside the scale's wrapper.
        if (window.Content is not Control content)
            return;

        void Apply(object? sender, PropertyChangedEventArgs? e)
        {
            content.Opacity = opacity(settings) / 100d;
            if (scale is not null)
                uiScale?.RefreshWindow(window);
        }

        settings.PropertyChanged += Apply;
        window.Closed += (_, _) => settings.PropertyChanged -= Apply;
        Apply(null, null);
    }

    // A see-through panel filled in towards solid (an opacity slider past 60 %, SettingsFlyoutViewModel.BackdropFill); its
    // brush is looked up from a control under the theme.
    internal static void FillBackdrop(Control from, Border backdrop, string brushKey, double fill)
    {
        if (from.TryFindResource(brushKey, out var value) && value is ISolidColorBrush { Color: var color })
            backdrop.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(color.A + (255 - color.A) * fill), color.R, color.G, color.B));
    }

    // The details opacity slider on a details card (the flyout's, a details frame's): its content fades, the card fills in.
    // from: where the brush is found (the card itself unless it isn't shown yet).
    internal static void ApplyDetailOpacity(Control view, Border card, SettingsFlyoutViewModel settings, Control? from = null)
    {
        view.Opacity = settings.DetailContentOpacity;
        FillBackdrop(from ?? card, card, "OverlayBrush.DetailBackdrop", settings.DetailBackdropFill);
    }

    // A details frame (Open details in own frame) with the slider as it moves.
    internal static void AttachDetail(Window window, Border card, SettingsFlyoutViewModel settings)
    {
        void Apply(object? sender, PropertyChangedEventArgs? e)
        {
            if (e is null || e.PropertyName == nameof(SettingsFlyoutViewModel.DetailOpacityPercent))
                ApplyDetailOpacity(card, card, settings);
        }

        settings.PropertyChanged += Apply;
        window.Closed += (_, _) => settings.PropertyChanged -= Apply;
        Apply(null, null);
    }
}
