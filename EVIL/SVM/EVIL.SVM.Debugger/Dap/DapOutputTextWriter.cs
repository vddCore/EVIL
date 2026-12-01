namespace EVIL.SVM.Debugger.Dap;

using System.IO;
using System.Text;

internal sealed class DapOutputTextWriter(DapServer server, string category) : TextWriter
{
    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
        => server.SendOutput(category, value.ToString());

    public override void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            server.SendOutput(category, value);
        }
    }

    public override void Write(char[] buffer, int index, int count)
        => Write(new string(buffer, index, count));
}