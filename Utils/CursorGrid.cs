using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;
using System;

namespace io.github.toyota32k.BooLib.Utils; 
public class CursorGrid : Grid {
    InputCursor WaitCursor = InputSystemCursor.Create(InputSystemCursorShape.Wait);
    public bool Busy {
        get => ProtectedCursor == WaitCursor;
        set => SetWaitCursor(value);
    }
    private void SetWaitCursor(bool wait) {
        if (wait == Busy) return;
        ProtectedCursor = wait
            ? WaitCursor
            : null;   // null に戻すと既定のカーソル（矢印）になる
    }
    private sealed class Waiter : IDisposable {
        private readonly CursorGrid _grid;
        public Waiter(CursorGrid grid) {
            _grid = grid;
            _grid.SetWaitCursor(true);
        }
        public void Dispose() {
            _grid.SetWaitCursor(false);
        }
    }

    public IDisposable Wait() {
        return new Waiter(this);
    }
}
