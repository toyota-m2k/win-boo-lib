using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace io.github.toyota32k.BooLib.Media;

public class ConvertResult : IConvertResult {
    public bool Result { get; }
    public Exception? Exception { get; }
    public IAnalysis Before { get; }
    public IAnalysis After { get; }
    public ConvertResult(bool result, IAnalysis before, IAnalysis after, Exception? ex) {
        Result = result;
        Before = before;
        After = after;
        Exception = ex;
    }
    public static ConvertResult Error(Exception e, IAnalysis before) {
        return new ConvertResult(false, before, Analysis.Empty, e);
    }
    public static ConvertResult Success(IAnalysis before, IAnalysis after) {
        return new ConvertResult(true, before, after, null);
    }
    public override string ToString() {
        var sb = new StringBuilder();
        return sb
            .Append("Convert Result:").Append("\r\n")
            .Append("Result: ").Append(Result).Append("\r\n")
            .Append("Size: ")
            .Append(Before.Size.ToString("N0", CultureInfo.InvariantCulture))
            .Append(" --> ")
            .Append(After.Size.ToString("N0", CultureInfo.InvariantCulture))
            .Append("\r\n")
            .Append(Before.ToString())
            .Append("-------------------------------------\r\n")
            .Append(After.ToString())
            .Append("-------------------------------------\r\n")
            .ToString();
    }
}
