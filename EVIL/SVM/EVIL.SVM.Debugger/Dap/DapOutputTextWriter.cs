namespace EVIL.SVM.Debugger.Dap;

using System;
using System.IO;
using System.Text;

internal sealed class DapOutputTextWriter(Action<string, string> sendOutput, string category) : TextWriter
{
    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
        => sendOutput(category, value.ToString());

    public override void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            sendOutput(category, value);
        }
    }

    public override void Write(char[] buffer, int index, int count)
        => Write(new string(buffer, index, count));
}