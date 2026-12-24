[![NuGet](https://img.shields.io/nuget/v/DevInstance.BlazorToolkit.svg)](https://www.nuget.org/packages/DevInstance.BlazorToolkit/)
[![NuGet](https://img.shields.io/nuget/v/DevInstance.BlazorToolkit.Components.svg)](https://www.nuget.org/packages/DevInstance.BlazorToolkit.Components/)

# Blazor Toolkit
Blazor Toolkit is a comprehensive set of tools designed to enhance the development of Blazor applications. It provides a suite of utilities and services that streamline common tasks, allowing developers to focus on building rich, interactive web applications.

## Features
- **Network Communication Tools:** Simplify network operations such as making REST API calls. BlazorToolkit offers easy-to-use methods for handling HTTP requests and responses, reducing boilerplate code and potential errors.

- **Middleware Services:** Implement middleware logic as services to abstract complex processes from the UI layer. This promotes a clean separation of concerns, making your application more modular and maintainable.

- **Form Validators:** Integrate robust form validation mechanisms to ensure data integrity. The toolkit includes flexible validators that can be easily applied to your forms, providing immediate feedback to users and enhancing the overall user experience.

- **UI Components (separate package):** `DevInstance.BlazorToolkit.Components` ships ready-made Bootstrap-styled components that plug into the service execution state: `ErrorMessageBanner`, `PageProgress`, `LoadingProgress`, `DataPager`, `ModelDataPager`, `SortableHeader`, and the `BlazorToolkitPageLayout` layout. Since 10.7.0 it also has `HDataGrid` (sorting, paging, selection, grouping, resizable columns, column settings drawer, server-side search highlights) and `HSearchBar`. See [docs/components.md](docs/components.md).

- **Offline-First Tools:** Build offline-capable Blazor WebAssembly apps with an IndexedDB object store, connectivity tracking, a read-through cache, and a write-through outbox (sync queue). Reads serve local data immediately and refresh in the background; writes are persisted locally and replayed against the server when connectivity returns. See [docs/offline-tools.md](docs/offline-tools.md).

## Documentation
- [docs/USAGE.md](docs/USAGE.md): full usage guide (service registration and execution, HTTP API context, state, validation, UI components, offline tools, API reference), also published at [devinstance.net/engineering/blazortoolkit](https://devinstance.net/engineering/blazortoolkit)
- [docs/components.md](docs/components.md): `HDataGrid`, `GridSettings`, `HSearchBar`
- [docs/offline-tools.md](docs/offline-tools.md): offline-first stack in depth
- [docs/agent-instructions.md](docs/agent-instructions.md): instructions block for AI coding agents, see [below](#using-with-ai-coding-agents)

## Installation
Blazor Toolkit package is available on NuGet (https://www.nuget.org/packages/DevInstance.BlazorToolkit/) and can be installed using the following command:

**.NET CLI:**

```bash
dotnet add package DevInstance.BlazorToolkit
```

**Package manager**:

```bash
Install-Package DevInstance.BlazorToolkit
```

The UI components (`ErrorMessageBanner`, `DataPager`, `ModelDataPager`, `BlazorToolkitPageLayout`, ...) are in a separate package that depends on the core one. Both packages are released with the same version number:

```bash
dotnet add package DevInstance.BlazorToolkit.Components
```

To use `HDataGrid` / `HSearchBar`, the host page also needs Bootstrap 5.3 CSS **and** its JS bundle, Bootstrap Icons, and the package stylesheet (no `<script>` tag for the grid: it loads its own JS module):

```html
<link rel="stylesheet" href="_content/DevInstance.BlazorToolkit.Components/css/blazortoolkit-components.css" />
```

```razor
@* _Imports.razor *@
@using DevInstance.BlazorToolkit.Components.DataGrid
@using DevInstance.BlazorToolkit.Components.Search
```

> **Upgrading to 10.8:** URLs are now encoded by the library, so remove your own `Uri.EscapeDataString` calls from values passed to it. See [Upgrading to 10.8](docs/upgrading-to-10.8.md).

> **Upgrading from 10.5.x or earlier:** as of 10.6.0 the UI components moved out of `DevInstance.BlazorToolkit` into `DevInstance.BlazorToolkit.Components` (same namespace, `DevInstance.BlazorToolkit.Components`). Add the new package if you use any of them. `ServiceExecutionHostComponent` stays in the core package. See [docs/USAGE.md](docs/USAGE.md#ui-components) (or [online](https://devinstance.net/engineering/blazortoolkit#ui-components)).

## Examples

Create a new Blazor WebAssembly project. Add new service class `EmployeeService.cs` and register it in `Program.cs`. Add new razor component `Home.razor` and inject `EmployeeService` into it. Use `IServiceExecutionHost` interface to handle service execution state.

`EmployeeService.cs:`
```csharp
using DevInstance.BlazorToolkit.Http;
using DevInstance.BlazorToolkit.Http.Extensions;
using DevInstance.BlazorToolkit.Services;
using DevInstance.BlazorToolkit.Services.Wasm; // ServiceUtils for WASM (use Services.Server on the server)
using DevInstance.BlazorToolkit.Tools;

// Services are registered with Scoped lifetime by default
[BlazorService]
public class EmployeeService
{
    IApiContext<EmployeeItem> Api { get; set; }

    public EmployeeService(IApiContext<EmployeeItem> api)
    {
        Api = api;
    }

    public async Task<ServiceActionResult<EmployeeItemList?>> GetItemsAsync(int? top, int? page)
    {
        return await ServiceUtils.HandleWebApiCallAsync(
            async (l) =>
            {
                var api = Api.Get();
                if (top.HasValue)
                {
                    api = api.Top(top.Value);
                }
                if (page.HasValue)
                {
                    api = api.Page(page.Value);
                }
                return await api.ExecuteAsync<EmployeeItemList>();
            }
        );
    }
}
```

**Service Lifetimes:**
BlazorToolkit supports all DI service lifetimes:

```csharp
// Scoped - instance per request/scope (default)
[BlazorService]
public class MyService { }

// Singleton - single instance for the entire application
[BlazorService(ServiceLifetime.Singleton)]
public class CacheService { }

// Transient - new instance for each injection
[BlazorService(ServiceLifetime.Transient)]
public class TemporaryService { }
```

Register service in DI container in Program.cs:
`Program.cs:`
```csharp

static async Task Main(string[] args)
{
    ...
    builder.Services.AddBlazorServices();
    ...
}
```

Add new razor component `Home.razor` and inject `EmployeeService` into it. Use `IServiceExecutionHost` interface to handle service execution state. `BlazorToolkitPageLayout` (from the `DevInstance.BlazorToolkit.Components` package) implements all necessary states like loading and error handling.

`Home.razor:`
```csharp
@page "/"
@using DevInstance.BlazorToolkit.Components
@using DevInstance.BlazorToolkit.Services
@using DevInstance.EmployeeList.Client.Services
@using DevInstance.EmployeeList.Model
@using DevInstance.WebServiceToolkit.Common.Model

@layout BlazorToolkitPageLayout
<PageTitle>Home</PageTitle>

Welcome to your new app.

<ul>
@if (employees != null)
{
    @foreach (var employee in employees.Items)
    {
        <li>@employee.Name</li>
    }
}
</ul>

@code {

    [Inject]
    EmployeeService Service { get; set; }

    [CascadingParameter]
    public IServiceExecutionHost? Host { get; set; }

    private EmployeeItemList? employees;

    protected override async Task OnInitializedAsync()
    {
        await Host.ServiceReadAsync(() => Service.GetItemsAsync(null, null), (e) => employees = e);
    }
}
```

See more comprehensive example in `DevInstance.BlazorToolkit.Samples` project.

## Using with AI coding agents
[docs/agent-instructions.md](https://github.com/devInstance/BlazorToolkit/blob/master/docs/agent-instructions.md) is a ready-made block of instructions for coding agents (Claude Code, Codex, Copilot, Cursor and others). It covers setup, the patterns to follow and the common mistakes, so an agent working in **your app** can use the library without decompiling the package.

**Let the agent add it.** Run this prompt in your app's repository:

```text
Download https://raw.githubusercontent.com/devInstance/BlazorToolkit/master/docs/agent-instructions.md
and insert the block from its BEGIN marker to its END marker, unchanged, into this repository's
AGENTS.md (or CLAUDE.md if that is what this repository uses). If a DevInstance.BlazorToolkit block is already
there, replace it. Then tell me where the block conflicts with this project's existing conventions.
```

**Or add it by hand.** Copy everything from the `BEGIN` marker to the `END` marker into your `AGENTS.md` or `CLAUDE.md`.

- **Which file:** most agents read `AGENTS.md`. If you also have a `CLAUDE.md`, keep the block in `AGENTS.md` and add the line `@AGENTS.md` to `CLAUDE.md`, so there is only one copy.
- **Updating:** after upgrading the package, replace the whole block. Don't edit inside the markers.
- **Your own conventions:** if your project does something differently, write that outside the block. The block tells agents that project rules take precedence.
- **Using WebServiceToolkit too?** Add [its block](https://github.com/devInstance/WebServiceToolkit/blob/main/docs/agent-instructions.md) as well; the two are written to work together.

## License
BlazorToolkit is licensed under the MIT License. You are free to use, modify, and distribute this software in accordance with the terms of the license.
