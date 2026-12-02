# Add custom `DynamicValue` extension types from a .NET host
Use a `DynamicValue` extension when a .NET application hosting EVIL needs to pass a domain value into the virtual machine without converting it to a built-in value or exposing its implementation to VIK. This guide uses the EVIL SVM APIs for the host example - other VMs can use the same VIK extension contract with their own global-value and execution APIs.

An extension consists of a CLR payload, a stable extension identifier, and an `IDynamicValueExtension` wrapper. EVIL can test the extension category and identifier, but it does not automatically expose the CLR payload to script code. Host code can retrieve the payload and can choose to expose narrow operations through its own host API.

## Choose an extension identifier
An extension ID is a case-sensitive identity shared by the wrapper, EVIL type checks, and any serializer codec. It must begin with an ASCII letter and contain only ASCII letters and digits. Choose a stable, unique ID and include a version suffix when incompatible payload or serialized formats may coexist. For example, `HostOrderIdV1` is valid, while `host.order-id`, `_HostOrderId`, and `1HostOrderId` are not.

## Define the payload and wrapper
The `DynamicValueExtension<T>` helper implements `IDynamicValueExtension` when a comparer and two formatting functions are sufficient. This example wraps an immutable order identifier:

```csharp
using System;
using System.Collections.Generic;
using EVIL.VM.VIK.TypeSystem;

public sealed record OrderId(Guid Value);

public static class OrderIdExtension
{
    public const string Id = "HostOrderIdV1";

    public static IDynamicValueExtension Wrap(OrderId value)
        => new DynamicValueExtension<OrderId>(
            DynamicValueType.Extension,
            value,
            EqualityComparer<OrderId>.Default,
            orderId => $"OrderId({orderId.Value:D})",
            orderId => orderId.Value.ToString("D"),
            Id
        );
}
```

The two formatters are for VM display and value text; they are not a serialization format. `DynamicValueExtension<T>` considers values equal when their generic payload type, value type, extension ID, and payload comparison match. The supplied comparer must be consistent with its hash behavior, and payload state used in equality should not be mutated while the value is used as a table key.

Implement `IDynamicValueExtension` directly when a different equality policy, hash code, or representation is required. The implementation supplies `ValueType`, `ExtensionId`, `Value`, `IsEqualTo`, `GetValueHashCode`, `ToDisplayString`, and `ToValueString`. Equal extensions must have equal hashes. Use `DynamicValueType.Extension` for independent custom value kinds rather than assigning new meanings to existing built-in tags.

## Wrap a value explicitly
Create the wrapper and pass it to `DynamicValue.FromExtension`. This path needs no factory registration:

```csharp
var orderId = new OrderId(Guid.NewGuid());

DynamicValue value = DynamicValue.FromExtension(
    OrderIdExtension.Wrap(orderId)
);
```

`DynamicValue.FromExtension` accepts any `IDynamicValueExtension`. You can also construct a `DynamicValue` directly from that interface. Both forms preserve the extension's declared `ValueType` - for a custom extension, set it to `DynamicValueType.Extension`.

## Pass the extension to EVIL code
For the EVIL SVM, put the value in the VM's global table before scheduling a compiled chunk. The script can use generic and named extension checks - a named check compares the ID exactly. `typeof(Extension<Name>)` returns the name as a string and does not inspect a runtime value.

```csharp
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.TypeSystem;

var vm = new VirtualMachine();
vm.Global["order_id"] = DynamicValue.FromExtension(
    OrderIdExtension.Wrap(new OrderId(Guid.NewGuid()))
);

var compiler = new Compiler();
var chunk = compiler.Compile("""
    has_extension = order_id is Extension;
    is_order_id = order_id is Extension<HostOrderIdV1>;
    is_not_other_id = order_id !is Extension<OtherOrderIdV1>;
    extension_name = typeof(Extension<HostOrderIdV1>);
    """, "host-extension.vil");

vm.MainFiber.Schedule(chunk);
vm.Run();
await vm.MainFiber.BlockUntilFinishedAsync();
vm.Stop();
```

After execution, `has_extension` and `is_order_id` are `true`, `is_not_other_id` is `true`, and `extension_name` is the string `HostOrderIdV1`. The matching ID in source must be the same ID used by the wrapper, including its letter casing.

`typeof!(order_id)` remains native-object-only and returns `nil` for an extension. The `Extension<Name>` type token is for type checking and retrieving the declared name, not a way to access the payload from EVIL. If scripts need operations on the domain value, expose only the host functions or methods they require.

## Marshal the extension inside a Table
An SVM marshaling adapter can represent an `OrderId` as a table while keeping its typed extension value in a field. Since a `DynamicValue` has one top-level type, the resulting value is a table; the nested `id` value remains an extension and can still be checked by its ID in EVIL.

```csharp
using System;
using EVIL.SVM.ExecutionEngine.Marshaling.Adapters;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

public sealed class OrderIdTableAdapter : IValueAdapter<OrderId>
{
    public DynamicValue ToDynamicValue(OrderId value)
        => new Table
        {
            ["id"] = DynamicValue.FromExtension(
                OrderIdExtension.Wrap(value)
            )
        };

    public OrderId FromDynamicValue(DynamicValue value)
    {
        if (value.Type != DynamicValueType.Table)
        {
            throw new InvalidCastException($"Expected an EVIL table, found '{value.Type}'.");
        }

        DynamicValue idValue = value.Table!["id"];
        if (idValue.Type != DynamicValueType.Extension
            || idValue.Extension?.ExtensionId != OrderIdExtension.Id)
        {
            throw new InvalidCastException("The EVIL table must contain a HostOrderIdV1 extension in 'id'.");
        }

        return idValue.GetExtensionValue<OrderId>()
            ?? throw new InvalidCastException("The extension has an unexpected payload type.");
    }
}
```

Register the adapter with the SVM instance before marshaling. The table's `id` field remains available for the named extension type check, while the adapter validates the table shape, extension ID, and CLR payload when converting it back:

```csharp
using System;
using EVIL.SVM.ExecutionEngine;
using EVIL.VM.VIK.TypeSystem;

var vm = new VirtualMachine();
vm.Marshal.Register(new OrderIdTableAdapter());

OrderId original = new(Guid.NewGuid());
DynamicValue orderTable = vm.Marshal.ToDynamicValue(original);
vm.Global["order"] = orderTable;

OrderId restored = vm.Marshal.ToNative<OrderId>(orderTable);
```

EVIL code can check the nested extension without treating the whole table as an extension:

```evil
is_order_id = order.id is Extension<HostOrderIdV1>;
```

This adapter is for CLR-to-EVIL marshaling, not binary serialization. If the table is later serialized by a VM serializer that uses the extension-codec mechanism, register the `HostOrderIdV1` codec as described below.

## Read the extension back in .NET
The host can inspect the tag and extension ID, then recover the typed payload with `GetExtensionValue<T>()`:

```csharp
DynamicValue result = vm.Global["order_id"];

if (result.Type != DynamicValueType.Extension
    || result.Extension?.ExtensionId != OrderIdExtension.Id)
{
    throw new InvalidOperationException("The global is not a HostOrderIdV1 extension.");
}

OrderId orderId = result.GetExtensionValue<OrderId>()
    ?? throw new InvalidOperationException("The extension has an unexpected payload type.");
```

The extension ID identifies the extension contract; `GetExtensionValue<T>()` checks the CLR payload type. Keep both checks when values can come from untrusted or loosely typed boundaries.

## Optionally register a CLR-type factory
When host code frequently wraps a particular CLR type, register a factory once during application initialization. Then `DynamicValue.FromObject` automatically creates the extension:

```csharp
DynamicValueExtensionRegistry.Register<OrderId>(OrderIdExtension.Wrap);

DynamicValue value = DynamicValue.FromObject(
    new OrderId(
        Guid.NewGuid()
    )
);
```

Factory registrations are process-wide, keyed by the exact runtime CLR type, and cannot be registered twice for the same type. A registration for a base class does not match derived-class instances. Without a matching factory, `DynamicValue.FromObject` represents an ordinary CLR object as `DynamicValueType.NativeObject`; use `FromExtension` when you need explicit and local control over wrapping.

## Add serialization when needed
An extension is not automatically serializable. If the selected VM serializer uses VIK's extension-codec mechanism, implement `IDynamicValueExtensionCodec` for the same extension ID and register it with `DynamicValueExtensionCodecRegistry`. The codec should validate its payload and return an extension with the expected ID and value type. See [Serialize extension values](vm-implementation-kit.md#serialize-extension-values) for a complete codec example and details about VM serializers.