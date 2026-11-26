using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Windows.Storage.Pickers;

namespace io.github.toyota32k.BooLib.Utils;

public class FolderPickerBuilder {
    //private PickerLocationId _pickerLocationId = PickerLocationId.Unspecified;
    //private string? _commitButtonText = null;
    //private string? _identifier = null;
    private FolderPicker _picker;

    private FolderPickerBuilder(Window parentWindow) {
        _picker = new FolderPicker(parentWindow.AppWindow.Id);

        // Set options for your folder picker
        //_picker.FileTypeFilter.Add("*");
    }

    public static FolderPickerBuilder Create(Window parentWindow) => new FolderPickerBuilder(parentWindow);

    public FolderPickerBuilder SetTitle(string title) {
        _picker.Title = title;
        return this;
    }

    public FolderPickerBuilder SetSuggestedStartLocation(PickerLocationId locationId) {
        _picker.SuggestedStartLocation = locationId;
        return this;
    }
    public FolderPickerBuilder SetIdentifier(string identifier) {
        _picker.SettingsIdentifier = identifier;
        return this;
    }
    public FolderPickerBuilder SetCommitButtonText(string commitButtonText) {
        _picker.CommitButtonText = commitButtonText;
        return this;
    }

    public FolderPickerBuilder SetViewMode(PickerViewMode mode) {
        _picker.ViewMode = mode;
        return this;
    }

    public FolderPicker Build() {
        return _picker;
    }

    public async Task<string?> PickAsync() {
        return (await _picker.PickSingleFolderAsync())?.Path;
    }
}

public class FileOpenPickerBuilder {
    public static string NormalizeExt(string ext) {
        if (ext.StartsWith(".")) {
            return ext;
        } else {
            return "." + ext;
        }
    }

    private FileOpenPicker _picker;
    public FileOpenPickerBuilder(Window parentWindow) {
        _picker = new FileOpenPicker(parentWindow.AppWindow.Id);
    }
    public static FileOpenPickerBuilder Create(Window parentWindow) => new FileOpenPickerBuilder(parentWindow);

    public FileOpenPickerBuilder SetTitle(string title) {
        _picker.Title = title;
        return this;
    }

    public FileOpenPickerBuilder SetSuggestedStartLocation(PickerLocationId locationId) {
        _picker.SuggestedStartLocation = locationId;
        return this;
    }
    public FileOpenPickerBuilder SetIdentifier(string identifier) {
        _picker.SettingsIdentifier = identifier;
        return this;
    }
    public FileOpenPickerBuilder SetCommitButtonText(string commitButtonText) {
        _picker.CommitButtonText = commitButtonText;
        return this;
    }

    public FileOpenPickerBuilder SetViewMode(PickerViewMode mode) {
        _picker.ViewMode = mode;
        return this;
    }

    public FileOpenPickerBuilder AddExtension(string ext) {
        _picker.FileTypeFilter.Add(NormalizeExt(ext));
        return this;
    }
    public FileOpenPickerBuilder AddExtensions(params string[] exts) {
        foreach (var ext in exts) {

            _picker.FileTypeFilter.Add(NormalizeExt(ext));
        }
        return this;
    }
    public FileOpenPickerBuilder AddExtensionAny() {
        _picker.FileTypeFilter.Add("*");
        return this;
    }

    public FileOpenPickerBuilder AddFileType(string typeDescription, string ext, params string[] otherExts) {
        var extensions = new List<string>() { NormalizeExt(ext) };
        if (otherExts.Length > 0) {
            extensions.AddRange(otherExts.Select(NormalizeExt));
        }
        _picker.FileTypeChoices.Add(typeDescription, extensions);
        return this;
    }

    public FileOpenPicker Build() {
        if(_picker.FileTypeFilter.Count==0) {
            AddExtensionAny();
        }
        return _picker;
    }

    public async Task<string?> PickAsync() {
        return (await _picker.PickSingleFileAsync())?.Path;
    }
    public async Task<IReadOnlyList<string>?> PickMultiAsync() {
        var files = await _picker.PickMultipleFilesAsync();
        return files?.Select(f => f.Path).ToList();
    }
}

public class FileSavePickerBuilder {
    private FileSavePicker _picker;
    public FileSavePickerBuilder(Window parentWindow) {
        _picker = new FileSavePicker(parentWindow.AppWindow.Id);
    }
    public static FileSavePickerBuilder Create(Window parentWindow) => new FileSavePickerBuilder(parentWindow);

    public FileSavePickerBuilder SetTitle(string title) {
        _picker.Title = title;
        return this;
    }

    /**
     * ファイル ピッカーの設定の識別子を指定します。 
     * この識別子は、ファイル ピッカーの状態を保存および復元するために使用されます。
     */
    public FileSavePickerBuilder SetIdentifier(string identifier) {
        _picker.SettingsIdentifier = identifier;
        return this;
    }

    public FileSavePickerBuilder SetDefaultFileExtension(string ext) {
        _picker.DefaultFileExtension = ext;
        return this;
    }

    public FileSavePickerBuilder SetCommitButtonText(string commitButtonText) {
        _picker.CommitButtonText = commitButtonText;
        return this;
    }
    /**
     * PickerLocationId として最初の場所を指定します。 指定しない場合、 PickerLocationId.Unspecified が既定値として使用されます。
     */
    public FileSavePickerBuilder SetSuggestedStartLocation(PickerLocationId locationId) {
        _picker.SuggestedStartLocation = locationId;
        return this;
    }
    
    /**
     * 謎。
     * 公式ドキュメントに詳細説明なしw
     */
    public FileSavePickerBuilder SetSuggestedStartFolder(string dirPath) {
        _picker.SuggestedStartFolder = dirPath;
        return this;
    }

    /**
     * ユーザーがファイルを保存するために推奨されるフォルダー。
     */
    public FileSavePickerBuilder SetSuggestedFolder(string dirPath) {
        _picker.SuggestedFolder = dirPath;
        return this;
    }
    /**
     * ピッカーを開いたときに表示する既定のファイル名を指定します。 指定しない場合は、システムの既定値が使用されます。
     */
    public FileSavePickerBuilder SetSuggestedFileName(string name) {
        _picker.SuggestedFileName = name;
        return this;
    }

    public FileSavePickerBuilder ShowOverwritePrompt(bool flag) {
        _picker.ShowOverwritePrompt = flag;
        return this;
    }

    public FileSavePickerBuilder AddFileType(string typeDescription, string ext, params string[] otherExts) {
        var extensions = new List<string>() { FileOpenPickerBuilder.NormalizeExt(ext) };
        if (otherExts.Length > 0) {
            extensions.AddRange(otherExts.Select(FileOpenPickerBuilder.NormalizeExt));
        }
        _picker.FileTypeChoices.Add(typeDescription, extensions);
        return this;
    }

    public FileSavePicker Build() {
        return _picker;
    }

    public async Task<string?> PickAsync() {
        return (await _picker.PickSaveFileAsync())?.Path;
    }
}