using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// The bosses' attacks on the settings page of the frame "Next mechanic" (build 156, BossAttacksViewModel): which ones it
// shows, their names, and both as a file to pass on.
public partial class BossAttacksView : UserControl
{
    public BossAttacksView() => InitializeComponent();

    private void RenameClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: BossAttackRow row } button || DataContext is not BossAttacksViewModel attacks)
            return;

        attacks.IsHeld = true;
        CardFlyout.EditText(button, row.Name, BossMechanics.MaxNameLength, row.Rename).Closed += (_, _) => attacks.IsHeld = false;
    }

    // Export: to a JSON file picked as the rotation explorer's; with nothing changed yet it only says so.
    private async void ExportClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not BossAttacksViewModel attacks || TopLevel.GetTopLevel(this) is not { StorageProvider: var storage })
            return;

        var localization = attacks.Localization;
        try
        {
            if (attacks.Export() is not { } export)
            {
                Note(ExportButton, localization["BossAttacks_ExportNothing"]);
                return;
            }

            using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = localization["History_Export"],
                SuggestedFileName = string.Create(CultureInfo.InvariantCulture, $"boss-attacks-{DateTime.Now:yyyy-MM-dd}.json"),
                DefaultExtension = "json",
                FileTypeChoices = [JsonFiles(localization)],
                ShowOverwritePrompt = true,
            });
            if (file is null)
                return;

            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
                stream.SetLength(0);
            BossAttacksFile.Write(stream, export);
        }
        catch (Exception ex)
        {
            Note(ExportButton, string.Format(CultureInfo.CurrentCulture, localization["History_ExportFailed"], ex.Message));
        }
    }

    // Import: a JSON file picked as the rotation explorer's, read and checked (ImportFile).
    private async void ImportClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not BossAttacksViewModel attacks || TopLevel.GetTopLevel(this) is not { StorageProvider: var storage })
            return;

        var localization = attacks.Localization;
        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = localization["History_Import"], FileTypeFilter = [JsonFiles(localization)] });
            if (files.Count == 0)
                return;

            BossAttacksFile? import;
            using (var file = files[0])
            {
                await using var stream = await file.OpenReadAsync();
                import = BossAttacksFile.Read(stream);
            }

            await ImportFile(import);
        }
        catch (Exception ex)
        {
            Note(ImportButton, localization["BossAttacks_ImportRefused"] + Environment.NewLine + ex.Message);
        }
    }

    // A file read for the Import (null: refused): asks whether to take in only its names or its ticks as well, and once that's
    // done offers to take it back.
    internal async Task ImportFile(BossAttacksFile? file)
    {
        if (DataContext is not BossAttacksViewModel attacks)
            return;

        var localization = attacks.Localization;
        if (file is null)
        {
            Note(ImportButton, localization["BossAttacks_ImportRefused"]);
            return;
        }

        var answer = await CardFlyout.Ask(ImportButton, string.Format(CultureInfo.CurrentCulture, localization["BossAttacks_ImportAsk"], attacks.BossesIn(file)),
            localization["BossAttacks_ImportNames"], localization["BossAttacks_ImportAll"], localization["RotationExplorer_Cancel"]);
        if (answer is not (0 or 1))
            return;

        var undo = attacks.Import(file, ticks: answer == 1);
        if (await CardFlyout.Ask(ImportButton, localization["BossAttacks_Imported"], localization["Action_Close"], localization["BossAttacks_ImportUndo"]) == 1)
            undo();
    }

    private static FilePickerFileType JsonFiles(LocalizationService localization) => new(localization["BossAttacks_FileType"]) { Patterns = ["*.json"] };

    private static void Note(Control anchor, string text) =>
        CardFlyout.Create(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 320 }).ShowAt(anchor);
}
