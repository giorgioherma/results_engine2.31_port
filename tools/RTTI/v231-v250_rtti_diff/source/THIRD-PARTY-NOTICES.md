# Third-party notices

## RED4.RTTIDumper compatibility acknowledgment

RTTI Diff Analyzer is an independent tool compatible with JSON dumps generated
by the RED4.RTTIDumper project originally authored by Octavian Dima. This
distribution contains no RED4.RTTIDumper source code or binary. Compatibility
with its output format does not imply ownership, endorsement, or inclusion of
that project.

The Windows x64 binary distribution is built as a self-contained .NET 8
application and therefore redistributes Microsoft .NET runtime components.
Their governing license and notices are included verbatim at:

- `licenses/dotnet/LICENSE.txt`
- `licenses/dotnet/ThirdPartyNotices.txt`

The release evidence records the installed source path and SHA-256 hash for
both files, and the release verifier checks them.

## Model Context Protocol C# SDK

The application references `ModelContextProtocol` version 2.3.0, the official
C# SDK for the Model Context Protocol:

- project: Model Context Protocol C# SDK;
- source: https://github.com/modelcontextprotocol/csharp-sdk;
- package: https://www.nuget.org/packages/ModelContextProtocol/2.3.0;
- license: Apache-2.0 for the referenced 2.3.0 package. Earlier upstream
  releases used MIT; the package metadata restored for this pinned version is
  the authoritative redistribution license used here.

`ModelContextProtocol.Core` 2.3.0 is also Apache-2.0. The resolved runtime
dependency inventory below declares MIT in its NuGet package metadata:

- `Microsoft.Extensions.AI.Abstractions` 10.11.0;
- `Microsoft.Extensions.Caching.Abstractions` 10.0.13;
- `Microsoft.Extensions.Configuration.Abstractions` 10.0.13;
- `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.13;
- `Microsoft.Extensions.Diagnostics.Abstractions` 10.0.13;
- `Microsoft.Extensions.FileProviders.Abstractions` 10.0.13;
- `Microsoft.Extensions.Hosting.Abstractions` 10.0.13;
- `Microsoft.Extensions.Logging.Abstractions` 10.0.13;
- `Microsoft.Extensions.Options` 10.0.13;
- `Microsoft.Extensions.Primitives` 10.0.13;
- `System.Diagnostics.DiagnosticSource` 10.0.13;
- `System.IO.Pipelines` 10.0.13;
- `System.Net.ServerSentEvents` 10.0.13;
- `System.Text.Encodings.Web` 10.0.13;
- `System.Text.Json` 10.0.13.

The package licenses and required notices must be included in the final
self-contained distribution. The inventory is generated with
`dotnet list package --include-transitive` and re-audited before release.
The full Apache License 2.0 text distributed with the application is at
`licenses/mcp/Apache-2.0.txt`; its SHA-256 is recorded in
`release-evidence.json`. The pinned NuGet package metadata identifies the
upstream copyright as "© Model Context Protocol a Series of LF Projects, LLC."
The standalone HTML report continues to use no third-party or remote web assets.
Microsoft.NET.Test.Sdk and MSTest packages are development/test dependencies
only and are not included in the binary release.

The proprietary project terms in `LICENSE` are separate from these third-party notices.
