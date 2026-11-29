# EVIL.VM.VIK

`EVIL.VM.VIK` (VM Implementation Kit) is a library of reusable, VM-neutral runtime components for EVIL virtual machine implementations.

The package provides:
- `DynamicValue` and stable built-in value tags.
- Reusable `Table`, `Array`, collection interfaces, and `ValueStack` implementations.
- VM-neutral fiber lifecycle contracts, a concurrent fiber registry, and a stable ready queue.
- Extension-value, serialization-provider, and extension-codec contracts for VM-specific values and formats.

VIK does not include a compiler, bytecode interpreter, or debugger. Each VM supplies its own execution adapter and serializer; bytecode-specific behavior stays with the bytecode VM.