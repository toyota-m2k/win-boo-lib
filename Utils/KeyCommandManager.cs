using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Input;
using Windows.System;

namespace io.github.toyota32k.BooLib.Utils;

/**
 * コマンドの定義
 * Executable: 処理の内容（デリゲートまたは、ReactiveCommand）
 */
public class UTCommand {
    private static readonly UtLog Logger = KeyCommandManager.Logger;

    public int ID { get; private set; }
    public string Name { get; private set; }
    public string Description { get; private set; } = "";
    public Action? BreakAction { get; private set; } = null;
    public bool Repeatable { get; private set; } = false;

    private object? Executable;

    private UTCommand() {
        Executable = null;
        ID = 0;
        Name = "NOP";
    }

    public UTCommand(int id, string name, Action fn) {
        Executable = fn;
        Name = name;
        ID = id;
    }
    public UTCommand(int id, string name, Action<int> fn) {
        Executable = fn;
        Name = name;
        ID = id;
    }
    public UTCommand(int id, string name, ICommand fn) {
        Executable = fn;
        Name = name;
        ID = id;
    }

    public UTCommand SetBreakAction(Action? breakAction) {
        BreakAction = breakAction;
        return this;
    }
    public UTCommand SetDescription(string description) {
        Description = description;
        return this;
    }
    public UTCommand SetRepeatable(bool repeatable) {
        Repeatable = repeatable;
        return this;
    }

    public void Invoke(int count) {
        if (Executable == null) return;
        var action = Executable as Action;
        if (action != null) {
            action();
            return;
        }
        var action1 = Executable as Action<int>;
        if (action1 != null) {
            action1(count);
        }
        var command = Executable as ICommand;
        if (command != null) {
            command.Execute(count);
            return;
        }
        Logger.Error("invalid executable");
    }

    public static UTCommand NOP = new UTCommand();

    public override string ToString() {
        return string.IsNullOrWhiteSpace(Description) ? Name : Description;
    }

    #region Typical Command Factory

    public static UTCommand SimpleCmd(int id, string name, string desc, Action fn) {
        return new UTCommand(id, name, fn).SetDescription(desc);
    }
    public static UTCommand SimpleCmd(int id, string name, string desc,ICommand fn) {
        return new UTCommand(id, name, fn).SetDescription(desc);
    }
    public static UTCommand RepeatCmd(int id, string name, string desc, Action<int> fn, Action? breakFn=null) {
        return new UTCommand(id, name, fn).SetDescription(desc).SetRepeatable(true).SetBreakAction(breakFn);
    }
    public static UTCommand RepeatCmd(int id, string name, string desc, Action fn, Action? breakFn = null) {
        return new UTCommand(id, name, fn).SetDescription(desc).SetRepeatable(true).SetBreakAction(breakFn);
    }
    public static UTCommand RepeatCmd(int id, string name, string desc, ICommand fn, Action? breakFn = null) {
        return new UTCommand(id, name, fn).SetDescription(desc).SetRepeatable(true).SetBreakAction(breakFn);
    }

    #endregion
}


public class KeyCommandManager {
    public static UtLog Logger = new UtLog("KM");

    /**
     * コマンドヘルプ表示用データ
     */
    public class KeyMapHelpItem {
        public string Key { get; }
        public string Description { get; }
        public int ID { get; }
        public KeyMapHelpItem(VirtualKey key, UTCommand command, string optionKey = "") {
            Key = $"{optionKey}{key}";
            ID = command.ID;
            Description = command.ToString();
        }
    }

    #region Private Fields

    private Dictionary<int, UTCommand> CommandMap = new Dictionary<int, UTCommand>();
    private Dictionary<VirtualKey, UTCommand> SingleKeyCommands = new Dictionary<VirtualKey, UTCommand>();
    private Dictionary<VirtualKey, UTCommand> ControlKeyCommands = new Dictionary<VirtualKey, UTCommand>();
    private Dictionary<VirtualKey, UTCommand> ShiftKeyCommands = new Dictionary<VirtualKey, UTCommand>();
    private Dictionary<VirtualKey, UTCommand> ControlShiftKeyCommands = new Dictionary<VirtualKey, UTCommand>();

    //private ReactiveProperty<VirtualKey> ActiveKey { get; } = new ReactiveProperty<VirtualKey>(VirtualKey.None, ReactivePropertyMode.None);
    //private ReactiveProperty<bool> Ctrl { get; } = new ReactiveProperty<bool>(false, ReactivePropertyMode.None);
    //private ReactiveProperty<bool> Shift { get; } = new ReactiveProperty<bool>(false, ReactivePropertyMode.None);
    private VirtualKey ActiveKey {
        get;
        set {
            if (field != value) {
                field = value;
            }
            Kick();
        }
    }
    private bool Ctrl { get; set; }
    private bool Shift { get; set; }
    private int RepeatCount = 0;

    //private ReadOnlyReactiveProperty<UTCommand> CommandFlow { get; }
    private UTCommand CurrentCommand = UTCommand.NOP;
    private DisposableCollection mDisposer = new DisposableCollection();

    #endregion

    #region Construction

    public KeyCommandManager() {
    }

    #endregion

    #region Command Registration / Command Accessors

    /**
     * コマンドの登録
     */
    public KeyCommandManager RegisterCommand(params UTCommand[] commands) {
        foreach (var cmd in commands) {
            CommandMap[cmd.ID] = cmd;
        }
        return this;
    }

    public UTCommand? CommandOf(string name) {
        return CommandMap.Values.Where(c => c.Name == name).FirstOrDefault();
    }
    public UTCommand? CommandOf(int id) {
        return CommandMap.GetValue(id);
    }
    public UTCommand? this[int id] {
        get => CommandOf(id);
    }
    public UTCommand? this[string name] {
        get => CommandOf(name);
    }
    #endregion

    #region Command / VirtualKey Assignment

    public void AssignSingleKeyCommand(int id, VirtualKey key) {
        var cmd = this[id] ?? throw new ArgumentException($"invalid command id: {id}");
        SingleKeyCommands.Add(key, cmd);
    }
    public void AssignControlKeyCommand(int id, VirtualKey key) {
        var cmd = this[id] ?? throw new ArgumentException($"invalid command id: {id}");
        ControlKeyCommands.Add(key, cmd);
    }
    public void AssignShiftKeyCommand(int id, VirtualKey key) {
        var cmd = this[id] ?? throw new ArgumentException($"invalid command id: {id}");
        ShiftKeyCommands.Add(key, cmd);
    }
    public void AssignControlShiftKeyCommand(int id, VirtualKey key) {
        var cmd = this[id] ?? throw new ArgumentException($"invalid command id: {id}");
        ControlShiftKeyCommands.Add(key, cmd);
    }

    #endregion


    #region Public Operation

    public bool Enabled { get; private set; } = false;

    /**
     * キーイベントを受け取るUIElementを指定して、コマンドマネージャを有効化する。
     * すでに有効化されている場合は何もしない。
     */
    public void Enable(UIElement owner) {
        if (!Enabled) {
            Logger.Info($"Enabling KeyCommandManager");
            Cancel();
            KeyEventHandler _keyDownHandler = OnKeyDown;
            KeyEventHandler _keyUpHandler = OnKeyUp;

            mDisposer.Add(
                GenericDisposable.Create(
                prepareAction: () => {
                    owner.AddHandler(UIElement.PreviewKeyDownEvent, _keyDownHandler, true);
                    owner.AddHandler(UIElement.PreviewKeyUpEvent, _keyUpHandler, true);
                },
                disposeAction: () => {
                    owner.RemoveHandler(UIElement.PreviewKeyDownEvent, _keyDownHandler);
                    owner.RemoveHandler(UIElement.PreviewKeyUpEvent, _keyUpHandler);
                })
            );
            Enabled = true;
        }
    }

    /**
     * キーコマンドマネージャを停止・無効化する。
     * すでに無効化されている場合は何もしない。
     */
    public void Disable() {
        if (Enabled) {
            Logger.Info($"Disabling KeyCommandManager");
            mDisposer.Dispose();
            Enabled = false;
            Cancel();
        }
    }

    public void Cancel() {
        ActiveKey = VirtualKey.None;
        Ctrl = false;
        Shift = false;
        CurrentCommand = UTCommand.NOP;
    }

    public IEnumerable<KeyMapHelpItem> MakeHelpMessage() {
        return SingleKeyCommands.Select(p => new KeyMapHelpItem(p.Key, p.Value))
                .Concat(ControlKeyCommands.Select(p => new KeyMapHelpItem(p.Key, p.Value, "Ctrl+")))
                .Concat(ShiftKeyCommands.Select(p => new KeyMapHelpItem(p.Key, p.Value, "Shift+")))
                .Concat(ControlShiftKeyCommands.Select(p => new KeyMapHelpItem(p.Key, p.Value, "Ctrl+Shift+")))
                .OrderBy(t => t.ID);
    }

    public void Dispose() {
        Disable();
    }

    #endregion

    #region Key Event Handlers  (private)

    private void Kick() {
        var ctrl = Ctrl;
        var shift = Shift;
        var key = ActiveKey;
        UTCommand cmd = UTCommand.NOP;
        if (key!=VirtualKey.None) {
            if (ctrl && shift) {
                cmd = ControlShiftKeyCommands.GetValue(key, UTCommand.NOP);
            } else if (ctrl) {
                cmd = ControlKeyCommands.GetValue(key, UTCommand.NOP);
            } else if (shift) {
                cmd = ShiftKeyCommands.GetValue(key, UTCommand.NOP);
            } else {
                cmd = SingleKeyCommands.GetValue(key, UTCommand.NOP);
            }
        }
        Execute(cmd);
    }


    private void Execute(UTCommand nextCommand) {
        if (CurrentCommand.ID != nextCommand.ID) {
            // 新規コマンド
            RepeatCount = 0;
            CurrentCommand?.BreakAction?.Invoke();
            CurrentCommand = nextCommand;
        }
        else if (!CurrentCommand.Repeatable) {
            // 前回と同一のコマンド
            // 繰り返しコマンドでなければ何もしない。
            return;
        }
        //LoggerEx.debug($"{CurrentCommand.Name}");
        CurrentCommand.Invoke(RepeatCount++);
    }

    public static bool DefaultSafeGuard(KeyRoutedEventArgs e) {
        var element = e.OriginalSource;
        return element switch {
            TextBox => false,
            ComboBox => false,
            Slider => e.Key is not (
                VirtualKey.Left or 
                VirtualKey.Right or 
                VirtualKey.Up or 
                VirtualKey.Down or 
                VirtualKey.PageDown or 
                VirtualKey.PageUp),
            _ => true
        };
    }
    public Func<KeyRoutedEventArgs, bool> SafeGuard { get; set; } = DefaultSafeGuard;


    private void OnKeyDown(object sender, KeyRoutedEventArgs e) {
        //LoggerEx.debug($"Key={e.Key}, Sys={e.SystemKey}, State={e.KeyStates}, Rep={e.IsRepeat}, Down={e.IsDown}, Up={e.IsUp}, Toggled={e.IsToggled}");
        if (!SafeGuard(e)) {
            Logger.Debug("key down guarded.");
            return;
        }
        Down(e.Key);
    }
    private void OnKeyUp(object sender, KeyRoutedEventArgs e) {
        //LoggerEx.debug($"Key={e.Key}, Sys={e.SystemKey}, State={e.KeyStates}, Rep={e.IsRepeat}, Down={e.IsDown}, Up={e.IsUp}, Toggled={e.IsToggled}");
        if (!SafeGuard(e)) {
            Logger.Debug("key down guarded.");
            return;
        }
        Up(e.Key);
    }

    private void Down(VirtualKey key) {
        Logger.Debug($"KeyDown: {key}");
        switch (key) {
            case VirtualKey.Control:
            case VirtualKey.LeftControl:
            case VirtualKey.RightControl:
                Ctrl = true;
                break;
            case VirtualKey.Shift:
            case VirtualKey.LeftShift:
            case VirtualKey.RightShift:
                Shift = true;
                break;
            default:
                ActiveKey = key;
                break;
        }
    }

    private void Up(VirtualKey key) {
        Logger.Debug($"KeyUp: {key}");
        switch (key) {
            case VirtualKey.Control:
            case VirtualKey.LeftControl:
            case VirtualKey.RightControl:
                Ctrl = false;
                break;
            case VirtualKey.Shift:
            case VirtualKey.LeftShift:
            case VirtualKey.RightShift:
                Shift = false;
                break;
            default:
                ActiveKey = VirtualKey.None;
                break;
        }
    }

    #endregion
}
