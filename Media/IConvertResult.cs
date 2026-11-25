using System;
using System.Collections.Generic;
using System.Text;

namespace io.github.toyota32k.BooLib.Media; 
public interface IConvertResult {
    bool Result { get; }
    Exception? Exception { get; }
    IAnalysis Before { get; }
    IAnalysis After { get; }
}
