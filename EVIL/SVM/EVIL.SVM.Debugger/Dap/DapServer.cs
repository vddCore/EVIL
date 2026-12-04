namespace EVIL.SVM.Debugger.Dap;

using System;
using System.IO;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public sealed class DapServer
{
    private readonly DapServerContext _context;
    private readonly DapProtocolConnection _connection;
    private readonly DapRequestDispatcher _requestDispatcher;

    public DapServer(Stream input, Stream output)
    {
        _connection = new DapProtocolConnection(input, output);
        _context = new DapServerContext(_connection, SendOutput);
        _requestDispatcher = new DapRequestDispatcher(_connection);
    }

    public DapServer(
        Stream input,
        Stream output,
        VirtualMachine? vm,
        DebuggerSession? session,
        Chunk? rootChunk)
        : this(input, output)
    {
        _context.Vm = vm;
        _context.Session = session;
        _context.RootChunk = rootChunk;

        if (vm != null)
        {
            _context.ConfigureCrashHandling(vm);
        }

        if (session != null)
        {
            _context.TrackInspectionState(session);
        }

        if (rootChunk != null)
        {
            _context.Chunks.RegisterChunkTree(rootChunk, session);
        }
    }

    public async Task RunAsync()
    {
        while (_context.IsRunning)
        {
            var request = await _connection.ReadRequestAsync();

            if (request == null)
            {
                break;
            }

            try
            {
                await _requestDispatcher.DispatchAsync(request, _context);
            }
            catch (Exception exception)
            {
                _connection.SendErrorResponse(0, "error", exception.Message);
            }
        }
    }

    internal void SendOutput(string category, string output)
    {
        _context.SendOutput(category, output);
    }
}
