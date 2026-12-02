# EVIL VM Implementation Kit (VIK)
`EVIL.VM.VIK` is a reusable runtime library for authors building virtual machines for the EVIL language or compatible runtimes. It provides shared dynamic values, collections, stack primitives, and VM-neutral fiber support so each VM does not need to recreate those mechanisms.

This guide covers how to reference VIK, work with its value and collection APIs, define VM-specific values, and connect VIK primitives to a VM runtime.

## What VIK provides
- `DynamicValue`, the shared `DynamicValueType` tags along with dynamic value extension framework, codec and serializer contracts.
- Mutable `Table` and `Array` collections, collection interfaces, and `ValueStack`.
- Fiber lifecycle contracts, a concurrent registry, and a stable ready queue.

VIK does not provide a compiler, bytecode interpreter, complete fiber scheduler, or a debugger. A VM owns its execution model and debugger, and supplies the adapters and serialization behavior that fit that VM.

## Add VIK to a project
Reference `EVIL/VM/EVIL.VM.VIK/EVIL.VM.VIK.csproj` from a project in this repository instead. VIK is designed to be consumed independently and does not require any of the SVM-provided types.

The main namespaces are:

| Namespace | Purpose |
| --- | --- |
| `EVIL.VM.VIK.TypeSystem` | `DynamicValue`, `DynamicValueType`, and  dynamic value extension contracts |
| `EVIL.VM.VIK.Collections` | `Table`, `Array`, collection interfaces, and `ValueStack` |
| `EVIL.VM.VIK.Concurrency` | Fiber contracts, registry, state, and ready queue |
| `EVIL.VM.VIK.Serialization` | Serializer and extension-codec contracts and registries |

## Working with dynamic values
`DynamicValue` is a readonly value container. It represents the built-in values `Nil`, `Number`, `String`, `Boolean`, `Table`, `Array`, and `TypeCode`, and can also hold an implementation-defined extension or a native object.

```csharp
using EVIL.VM.VIK.TypeSystem;

DynamicValue count = 12.0;
DynamicValue label = "worker";
DynamicValue enabled = true;
DynamicValue missing = DynamicValue.Nil;

if (count.Type == DynamicValueType.Number)
{
    double numericCount = count.Number;
}

if (label.Type == DynamicValueType.String)
{
    string? text = label.String;
}
```

The type-specific properties (`Number`, `Boolean`, `String`, `Table`, and `Array`) correspond to the value's `Type` - check `Type` before reading them. The type code constructor wraps a `DynamicValueType` as a value whose type is `DynamicValueType.TypeCode`:

```csharp
DynamicValue typeCode = DynamicValueType.Array;
DynamicValueType representedType = typeCode.TypeCode;
```

The implicit conversions are convenient for literals, but conversions from a `DynamicValue` to a CLR primitive are explicit and validate the value type. For example, `(double)count` succeeds for a number and throws `InvalidCastException` for other tags.

`DynamicValue.Equals` and the `==` operator use the value's type and value semantics. For extension-backed values, equality and hashing are delegated to the extension contract; see [Define a VM-specific dynamic value](#define-a-vm-specific-dynamic-value). Tables and arrays are mutable reference values, so equality should not be confused with a deep, immutable snapshot.

For explicit collection comparisons, `DynamicValueEquality.AreEqual` compares value semantics and `DynamicValueEquality.AreDeeplyEqual` also recursively compares nested tables and arrays. Deep comparison does not imply that extension payloads are recursively inspected; their own extension equality contract applies.

## Use arrays, tables, and stacks
VIK's `Array` is a resizable, indexed collection of `DynamicValue`. It is named `Array`, so use an alias when `System.Array` is also in scope:

```csharp
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using ValueArray = EVIL.VM.VIK.Collections.Array;

var values = new ValueArray(2);
values[0] = 10.0;
values[1] = "ten";
values.Push(DynamicValue.True);

DynamicValue first = values[0];
```

The integer indexer checks bounds and throws `ArrayException` for an invalid index. `Resize`, `Push`, `Insert`, `Delete`, `LeftShift`, and `RightShift` provide basic resizing and queue-like operations. The `DynamicValue` indexer requires a numeric index.

`Table` is a dynamic value keyed collection. Its indexer accepts `DynamicValue` keys and values, so common strings and numbers can be used directly through implicit conversions:

```csharp
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

var table = new Table();
table["name"] = "worker";
table["attempts"] = 3.0;

DynamicValue name = table["name"];
```

Tables and arrays implement `IDynamicValueCollection`; `IIndexableObject` and `IWriteableObject` expose read and write operations for VM components that need to work with indexable values. Tables also carry metatable-related state for VMs that use those mechanisms. VIK provides the data structures, not language-level operators: each VM decides how indexing, metamethods, and collection errors are exposed in its language.

`ValueStack` is a growable stack of dynamic values. It includes `TryPop` and `TryPeek` for non-throwing checks, plus checkpoint helpers useful to execution engines:

```csharp
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

var stack = new ValueStack();
stack.Push(1.0);
int checkpoint = stack.Count;
stack.Push("temporary");

stack.RestoreTo(checkpoint); // Discard values pushed after the checkpoint.
DynamicValue result = stack.Pop();
```

`RestoreTo` only accepts a count between zero and the current `Count`; it clears the discarded entries. `TrimExcess` can release unused capacity. These mutable collections and `ValueStack` are not general-purpose thread-safe containers; synchronize access if a VM shares them across threads.

## Define a VM-specific dynamic value

Use an extension value when a VM needs a value that does not belong to VIK's built-in model—for example, a register reference, a VM-specific callable, or a domain object. Do not make VIK depend on the VM's concrete value class. Wrap that class in an `IDynamicValueExtension` implementation or use the provided `DynamicValueExtension<T>` helper.

For a complete application-hosting walkthrough—including passing a custom value into EVIL code and retrieving it from a .NET host—see [Add custom `DynamicValue` extension types from a .NET host](dynamic-value-extension-types.md).

The following example adds a strongly typed unit identifier using the generic extension tag:

```csharp
using System;
using System.Collections.Generic;
using EVIL.VM.VIK.TypeSystem;

DynamicValue unitValue = DynamicValue.FromExtension(
    UnitIdValue.Wrap(new UnitId(Guid.NewGuid()))
);

if (unitValue.Type == DynamicValueType.Extension)
{
    UnitId? unitId = unitValue.GetExtensionValue<UnitId>();
}

public sealed record UnitId(Guid Value);

public static class UnitIdValue
{
    public const string Id = "ExampleVmUnitIdV1";

    public static IDynamicValueExtension Wrap(UnitId value)
        => new DynamicValueExtension<UnitId>(
            DynamicValueType.Extension,
            value,
            EqualityComparer<UnitId>.Default,
            unit => $"UnitId({unit.Value:D})",
            unit => unit.Value.ToString("D"),
            Id
        );
}
```

`IDynamicValueExtension` defines the contract each extension must fulfill:

- `ValueType` identifies the dynamic-value tag. Use `DynamicValueType.Extension` for new VM-specific kinds unless your value intentionally has the semantics of an existing tag.
- `ExtensionId` is a stable identifier beginning with an ASCII letter and containing only ASCII letters and digits. Give independently defined extensions unique IDs; include a format/version component if incompatible serialized forms may coexist.
- `Value` exposes the underlying CLR value to VM code that understands the extension.
- `IsEqualTo` and `GetValueHashCode` define equality and hashing. Equal extension values must have equal hashes. Keep equality and hash behavior stable while a value is used as a table key; mutable key state can make lookups unreliable.
- `ToDisplayString` and `ToValueString` provide VM-friendly display text. Choose formats intentionally; display output is not a serialization format.

`DynamicValueExtension<T>` is useful when a comparer and formatters are sufficient. It considers two wrappers equal when they use the same `T`, `ValueType`, and `ExtensionId`, and their values compare equal using the supplied comparer. Implement `IDynamicValueExtension` directly when a different equality policy or representation is needed.

### Register a factory for a CLR type
You can register an extension factory to let `DynamicValue.FromObject` (or the `DynamicValue(object?)` constructor) wrap instances of a CLR type automatically:

```csharp
public static class VmInitialization
{
    public static void RegisterValueFactory()
        => DynamicValueExtensionRegistry.Register<UnitId>(UnitIdValue.Wrap);
}
```

Factories are looked up by the exact runtime CLR type; a factory for a base class does not automatically match derived instances. Registration is process-wide and a second registration for the same CLR type throws `InvalidOperationException`. Register factories once during VM initialization, before creating values. Without a registered factory, an ordinary object passed to `FromObject` is represented as `DynamicValueType.NativeObject`, not as an extension value.

The `DynamicValueType` enum already includes tags used by the existing bytecode VM, such as `Chunk`, `Error`, and `NativeFunction`. Use one of those tags only when your value has the same meaning and your VM correctly supplies all required behaviors. For independent value kinds, prefer the `Extension` tag and a stable extension identifier; do not reorder, reuse, or casually change existing tag values.

## Serialize extension values
VIK defines serializer contracts but does not choose a wire format or install a default serializer on its own. Each VM must provide an `IDynamicValueSerializer` for its built-in and VM-specific values. `DynamicValue.Serialize(stream, serializer)` and `DynamicValue.Deserialize(stream, serializer)` let a caller select a serializer explicitly. The convenience overloads without a serializer use `DynamicValueSerializerRegistry`, which holds one process-wide default provider; registering a second default throws.

For formats that use VIK's extension-codec convention, implement `IDynamicValueExtensionCodec` and register it with `DynamicValueExtensionCodecRegistry`. A codec is identified by its `ExtensionId` and serializes only the extension payload; the VM's serializer is responsible for handling the overall value format.

Codec registration enforces the letter-first alphanumeric identifier rule. Existing registrations and serialized values with punctuation-bearing IDs must be migrated by the caller; VIK does not rewrite legacy identifiers automatically.

```csharp
using System.IO;
using System.Text;
using EVIL.VM.VIK.Serialization;
using EVIL.VM.VIK.TypeSystem;

public static class UnitIdCodecRegistration
{
    public static void Register()
        => DynamicValueExtensionCodecRegistry.Register(new UnitIdCodec());
}

public sealed class UnitIdCodec : IDynamicValueExtensionCodec
{
    public string ExtensionId => UnitIdValue.Id;

    public void Serialize(IDynamicValueExtension extension, Stream stream)
    {
        if (extension.Value is not UnitId unitId)
        {
            throw new InvalidDataException(
                "Unexpected payload for UnitId extension."
            );
        }

        using var writer = new BinaryWriter(
            stream,
            Encoding.UTF8,
            leaveOpen: true
        );

        writer.Write(
            unitId.Value.ToByteArray()
        );
    }

    public IDynamicValueExtension Deserialize(Stream stream)
    {
        using var reader = new BinaryReader(
            stream,
            Encoding.UTF8,
            leaveOpen: true
        );

        byte[] bytes = reader.ReadBytes(16);
        
        if (bytes.Length != 16)
        {
            throw new EndOfStreamException("Truncated UnitId extension payload.");
        }

        return UnitIdValue.Wrap(
            new UnitId(
                new Guid(bytes)
            )
        );
    }
}
```

The codec must return an extension with the same `ExtensionId` and `ValueType` expected by the serializer. Register each codec once; duplicate extension identifiers throw `InvalidOperationException`. The current bytecode VM serializer uses this registry for `DynamicValueType.Extension` payloads and writes the identifier before the codec payload; another VM may choose to implement a different format. Keep the identifier and payload schema stable, version changes deliberately, validate lengths and values when reading, and do not deserialize untrusted data without the validation appropriate to your VM.

An extension is not automatically serializable just because it implements `IDynamicValueExtension`. If the selected VM serializer has no codec/provider for it, serialization should fail clearly rather than silently reinterpret it as a built-in value. `NativeObject` is also not a portable substitute for an extension: its serialization behavior is entirely VM-specific.

## Connect fiber support to a VM
VIK provides small VM-neutral primitives rather than a complete scheduler. `IFiberRuntime` supplies the state, registration ID, and collection-immunity properties needed by the registry. The VM owns the fiber object, state transitions, wait/resume rules, and the code that actually executes it.

```csharp
using EVIL.VM.VIK.Concurrency;

public sealed class VmFiber : IFiberRuntime
{
    public FiberState State { get; set; } = FiberState.Fresh;
    public int RegistrationId { get; set; }
    public bool ImmuneToCollection { get; set; }

    public void ExecuteSomeWork(ushort instructionBudget)
    {
        // Run this VM's execution unit for at most the requested budget.
    }
}

public sealed class VmFiberExecutionAdapter : IFiberExecutionAdapter<VmFiber>
{
    public void Execute(VmFiber fiber, ushort instructionBudget)
        => fiber.ExecuteSomeWork(instructionBudget);
}
```

Use `FiberRegistry<TFiber>` to assign IDs and keep track of live fibers, and `FiberReadyQueue<TFiber>` to order runnable fibers:

```csharp
using EVIL.VM.VIK.Concurrency;

public static class VmScheduling
{
    public static int Register(
        FiberRegistry<VmFiber> registry,
        FiberReadyQueue<VmFiber> readyQueue,
        VmFiber fiber)
    {
        int id = registry.Add(fiber); // Assigns RegistrationId.
        readyQueue.Enqueue(id, fiber);
        return id;
    }

    public static void RunOneTurn(
        FiberReadyQueue<VmFiber> readyQueue,
        VmFiberExecutionAdapter adapter,
        ushort instructionBudget)
    {
        FiberReadyEntry<VmFiber> next = readyQueue.Dequeue();
        adapter.Execute(next.Fiber, instructionBudget);
    }

    public static void CollectFinished(
        FiberRegistry<VmFiber> registry,
        int id,
        VmFiber fiber)
        => registry.RemoveFinished(id, fiber);
}
```

`FiberState` defines `Fresh`, `Running`, `Awaiting`, `Paused`, `Crashed`, and `Finished` - VIK does not enforce transitions between them. `RemoveFinished` removes only `Finished` or `Crashed` fibers that are not immune to collection. `FiberRegistry<TFiber>` uses a `ConcurrentDictionary`; `FiberReadyQueue<TFiber>` is a priority queue ordered by its turn and registration ID and is not thread-safe. Call `AdvanceTurn` at the point your scheduler considers a scheduling turn complete. The queue does not execute fibers, requeue them, handle wait dependencies, or cancel entries—those policies belong to the VM's scheduler.

## Design and integration guidance
- Keep interpreter, compiler, instruction or register representation, VM exception behavior, and debugger inspection in your VM project.

- Have the VM's execution adapter translate its own execution model into calls around VIK's fiber primitives; do not add VM-specific references to VIK.

- Use explicit extension contracts for VM-defined values instead of relying on arbitrary CLR objects for equality, hashing, display, or persistence.

- Treat built-in value tags and any persisted bytes as compatibility contracts. Add new VM-defined kinds with stable extension IDs rather than changing existing tags.

- Register global factories, codecs, and a default serializer once at process startup. If one process hosts multiple VM formats, prefer explicit `IDynamicValueSerializer` parameters rather than assuming a single global default can serve them all.

- Keep the VIK package boundary independent: consumers should need only `EVIL.VM.VIK` and the target framework, not the SVM or unpublished EVIL solution projects.

For the complete API and migration rationale, see the [VIK project package readme](../../EVIL/VM/EVIL.VM.VIK/README.md).