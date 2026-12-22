using System.Collections.Concurrent;
using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Markups;

public sealed class TranslateExtension(string key) : MarkupExtension
{
    public string Key { get; set; } = key;

    // Another key whose text takes Key's as {0}, e.g. the bottom bar's "Yours: {0}" around a column's hover text (build 142).
    public string? Format { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrEmpty(Key))
        {
            return AvaloniaProperty.UnsetValue;
        }

        return CompiledBinding.Create<LocalizedString, string>(p => p.Value, LocalizedString.For(Key, Format), mode: BindingMode.OneWay);
    }
}

internal sealed partial class LocalizedString : ObservableObject
{
    private static readonly ConcurrentDictionary<(string? Format, string Key), LocalizedString> _cache = new();
    private static readonly LocalizationService _service = Ioc.Default.GetRequiredService<LocalizationService>();

    static LocalizedString()
    {
        _service.LanguageChanged += static (_, _) =>
        {
            foreach (var entry in _cache.Values)
            {
                entry.OnPropertyChanged(nameof(Value));
            }
        };
    }

    private readonly string _key;
    private readonly string? _format;

    private LocalizedString(string key, string? format)
    {
        _key = key;
        _format = format;
    }

    public static LocalizedString For(string key, string? format = null)
        => _cache.GetOrAdd((format, key), static k => new LocalizedString(k.Key, k.Format));

    public string Value => _format is null ? _service.Get(_key) : string.Format(CultureInfo.CurrentCulture, _service.Get(_format), _service.Get(_key));
}
