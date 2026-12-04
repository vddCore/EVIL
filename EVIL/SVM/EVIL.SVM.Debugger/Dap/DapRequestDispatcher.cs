namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

internal sealed class DapRequestDispatcher
{
    private readonly IReadOnlyDictionary<string, IDapRequestHandler> _handlers;
    private readonly DapProtocolConnection _connection;

    internal IReadOnlyCollection<string> RegisteredCommands 
        => [.._handlers.Keys];
    
    public DapRequestDispatcher(DapProtocolConnection connection)
    {
        _connection = connection;
        _handlers = RegisterDapHandlers();
    }

    public Task DispatchAsync(DapRequest request, DapServerContext context)
    {
        if (request.Command != null && _handlers.TryGetValue(request.Command, out var handler))
        {
            return handler.HandleAsync(request, context);
        }

        _connection.SendErrorResponse(
            request.Seq,
            request.Command!,
            $"Command '{request.Command}' is not supported."
        );
        return Task.CompletedTask;
    }

    private Dictionary<string, IDapRequestHandler> RegisterDapHandlers()
    {
        var handlers = new Dictionary<string, IDapRequestHandler>(StringComparer.Ordinal);
        foreach (var handlerType in typeof(DapRequestDispatcher).Assembly.GetTypes())
        {
            if (!handlerType.IsClass
                || handlerType.IsAbstract
                || !typeof(IDapRequestHandler).IsAssignableFrom(handlerType))
            {
                continue;
            }

            var attribute = handlerType.GetCustomAttribute<DapRequestHandlerAttribute>();
            if (attribute == null)
            {
                throw new InvalidOperationException(
                    $"Request handler '{handlerType.FullName}' is missing {nameof(DapRequestHandlerAttribute)}."
                );
            }

            var handler = Activator.CreateInstance(handlerType, nonPublic: true) as IDapRequestHandler;
            if (handler == null)
            {
                throw new InvalidOperationException(
                    $"Request handler '{handlerType.FullName}' must have a parameterless constructor."
                );
            }

            if (!handlers.TryAdd(attribute.Command, handler))
            {
                throw new InvalidOperationException(
                    $"Multiple request handlers are registered for command '{attribute.Command}'."
                );
            }
        }

        return handlers;
    }
}