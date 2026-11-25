using System;
using System.Collections.Generic;
using System.Text;

namespace io.github.toyota32k.BooLib.Utils;

public class DisposableCollection : IDisposable {
    public readonly List<IDisposable> Disposables = new List<IDisposable>();
    public void Add(params IDisposable[] disposables) {
        Disposables.AddRange(disposables);
    }
    public void DisposeOne(IDisposable d) {
        Disposables.Remove(d);
        d.Dispose();
    }

    public void Dispose() {
        foreach (var disposable in Disposables) {
            disposable.Dispose();
        }
        Disposables.Clear();
    }
}
