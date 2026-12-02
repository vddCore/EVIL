## Agents

This document aims to guide the agents on how EVIL project is structured and how to work with it.

### Glossary:
EVIL - Ensign Virtual Interpreter Language  
SVM - Stack Virtual Machine  
RVM - Register Virtual Machine  
VIK - VM Implementation Kit  
DAP - Debugger Adapter Protocol  
LSP - Language Server Protocol

### Project structure
The EVIL project is organized into several directories and files, each serving a specific purpose.

```
Assessment/
 |-Benchmarks/ 
 |  \-EVIL.Assessment.Benchmarks.Scheduler: Fiber scheduler benchmarking
 |-Tests/
 |  |-Core/
 |  |  |-EVIL.Assessment.Tests.Core.Analysis: Static analyzer tests
 |  |  |-EVIL.Assessment.Tests.Core.Diagnostics: Compiler diagnostic tests
 |  |  |-EVIL.Assessment.Tests.Core.Grammar: Parser tests
 |  |  \-EVIL.Assessment.Tests.Core.Lexical: Lexer tests
 |  |-SVM/
 |  |  |-EVIL.Assessment.Tests.SVM: General SVM tests
 |  |  |-EVIL.Assessment.Tests.SVM.Concurrency: Fiber scheduler tests
 |  |  |-EVIL.Assessment.Tests.SVM.Debugger: Debugger, disassembler and Debugger Adapter Protocol tests
 |  |  |-EVIL.Assessment.Tests.SVM.FE: Front-end and Language Server Protocol tests
 |  |  |-EVIL.Assessment.Tests.SVM.Language: EVIL integration tests
 |  |  |-EVIL.Assessment.Tests.SVM.Optimization: Optimization regression tests
 |  |  |-EVIL.Assessment.Tests.SVM.Runtime: EVIL runtime tests
 |  |  \-EVIL.Assessment.Tests.SVM.Serialization: Chunk & table serializer tests
 |  \-EVIL.Assessment.Tests.Base: Base classes for all tests
 |-Documentation/
 |  |-Analyzers: Static analyzer system documentation and guides
 |  |-Debugger: Debugger, disassembler, DAP documentation and guides
 |  |-Syntax: EBNF for EVIL, Flex and Bison grammar definitions
 |  \-VIK: VM Implementation Kit documentation and guides
 \-EVIL/
    |-Core/
    |  |-EVIL.Core.Analysis: Static analyzer framework and engine
    |  |-EVIL.Core.Diagnostics: Diagnostic engine (compiler warnings, errors, etc.)
    |  |-EVIL.Core.Grammar: Parser and AST definitions
    |  \-EVIL.Core.Lexical: Lexer and token definitions
    |-SVM/
    |  |-EVIL.SVM: EVIL virtual machine implementation; compiler, disassembler, bytecode & execution engine
    |  |-EVIL.SVM.Debugger: DAP-enabled debugger for the SVM
    |  |-EVIL.SVM.FE: Front-end for the compiler, DAP and LSP
    |  \-EVIL.SVM.Runtime: EVIL native runtime, docgen engine and built-in scripts
    |-VM/
    |  \-EVIL.VM.VIK: VM Implementation Kit; minimal shared data types any VM implemented must have to support EVIL
    \-Shared/
       |-highlighters: VScode debugger/LSP extension, highlighters for code editors
       |-docs: miscellaneous documentation, e.g. for packages
       \-artwork: Project branding
```

### C# coding rules
- Comments explain *why* (especially unusual code patterns), not *what*.
- Adhere to the convention of **one file per translation unit** - avoid nested types.
- Avoid writing long classes, prefer modular architectures with small, specialized, focused types to monolithic classes.
- If a single class grows too large, consider breaking it down into multiple partial definitions following the template `{Type}.{Specialization}.cs`
- Avoid `//` comments. Prefer block comments styled in the following way:
```
/**
 * Comment content
 **/
```
- Do not write XML documentation in code unless asked to.
- When writing method invocation and the method has more than 2 arguments, prefer the following style:
```
MyMethod(
  argument1,
  argument2,
  argument3,
  argument4
);
```
- For every introduced language feature there needs to be a corresponding integration test fixture and unit tests.
- For every introduced feature that does not extend language only build exhaustive unit test.

### EVIL guide
- If asked to write EVIL code, use EVIL integration tests and grammar definitions as main guiding documents.
- If a function takes no arguments prefer omitting the parentheses, e.g  `fn function { ... }`.
- Prefer string interpolation `"x${expr}"` rather than string concatenation `"x" + @(expr)`.

### Documentation rules
- Use Markdown for all documentation.
- When documenting a feature meant to be consumed by the end-users, always include code examples; be it EVIL or C#.
- When writing EVIL Runtime features, make use of the documentation attributes the runtime provides.