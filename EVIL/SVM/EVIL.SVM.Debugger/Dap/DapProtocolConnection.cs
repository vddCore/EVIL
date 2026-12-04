namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

internal sealed class DapProtocolConnection
{
    private readonly Stream _input;
    private readonly Stream _output;
    private readonly Lock _writeLock = new();
    private readonly byte[] _singleByteBuffer = new byte[1];
    private int _seq = 1;

    public DapProtocolConnection(Stream input, Stream output)
    {
        _input = input;
        _output = output;
    }

    public async Task<DapRequest?> ReadRequestAsync()
    {
        while (true)
        {
            var header = await ReadHeaderAsync();

            if (header == null)
            {
                return null;
            }

            if (!header.TryGetValue("Content-Length", out var lengthStr)
                || !int.TryParse(lengthStr, out var contentLength))
            {
                continue;
            }

            var buffer = new byte[contentLength];
            var read = 0;
            while (read < contentLength)
            {
                var count = await _input.ReadAsync(buffer.AsMemory(read, contentLength - read));

                if (count == 0)
                {
                    break;
                }

                read += count;
            }

            var json = Encoding.UTF8.GetString(buffer, 0, read);

            if (string.IsNullOrWhiteSpace(json))
            {
                continue;
            }

            try
            {
                var request = JsonSerializer.Deserialize<DapRequest>(json);
                if (request != null)
                {
                    return request;
                }
            }
            catch (Exception exception)
            {
                SendErrorResponse(0, "error", exception.Message);
            }
        }
    }

    public void SendMessage(DapProtocolMessage message)
    {
        lock (_writeLock)
        {
            message.Seq = _seq++;

            var json = JsonSerializer.Serialize(
                message,
                message.GetType()
            );

            var bytes = Encoding.UTF8.GetBytes(json);
            var header = $"Content-Length: {bytes.Length}\r\n\r\n";
            var headerBytes = Encoding.UTF8.GetBytes(header);

            _output.Write(headerBytes, 0, headerBytes.Length);
            _output.Write(bytes, 0, bytes.Length);
            _output.Flush();
        }
    }

    public void SendErrorResponse(int reqSeq, string command, string message)
    {
        SendMessage(new DapResponse
        {
            RequestSeq = reqSeq,
            Command = command,
            Success = false,
            Message = message
        });
    }

    private async Task<Dictionary<string, string>?> ReadHeaderAsync()
    {
        var headerBytes = new List<byte>();

        while (true)
        {
            var count = await _input.ReadAsync(_singleByteBuffer.AsMemory());
            if (count == 0)
            {
                return null;
            }

            headerBytes.Add(_singleByteBuffer[0]);

            var length = headerBytes.Count;
            if (length >= 4
                && headerBytes[length - 4] == '\r'
                && headerBytes[length - 3] == '\n'
                && headerBytes[length - 2] == '\r'
                && headerBytes[length - 1] == '\n')
            {
                break;
            }
        }

        var headerText = Encoding.ASCII.GetString(
            headerBytes.ToArray(),
            0,
            headerBytes.Count - 4
        );
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in headerText.Split("\r\n", StringSplitOptions.None))
        {
            var parts = line.Split(':', 2);
            if (parts.Length == 2)
            {
                headers[parts[0].Trim()] = parts[1].Trim();
            }
        }

        return headers;
    }
}