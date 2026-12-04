namespace EVIL.SVM.Debugger.Dap;

using System;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
internal sealed class DapRequestHandlerAttribute : Attribute
{
    public DapRequestHandlerAttribute(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException("A request handler command is required.", nameof(command));
        }

        Command = command;
    }

    public string Command { get; }
}