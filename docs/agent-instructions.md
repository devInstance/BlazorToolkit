<!-- BEGIN DevInstance.BlazorToolkit (10.8.x) agent instructions
     Copy everything from this line to the END marker into the consuming app's AGENTS.md or CLAUDE.md.
     When updating, replace the whole block. Source: https://github.com/devInstance/BlazorToolkit/blob/master/docs/agent-instructions.md -->

## DevInstance.BlazorToolkit

This app uses `DevInstance.BlazorToolkit` (services, HTTP, component state, validation, offline) and optionally `DevInstance.BlazorToolkit.Components` (Bootstrap UI, `HDataGrid`). Keep both on the same version. Do not decompile the packages; use the rules below, then the full docs:

- Usage guide: https://raw.githubusercontent.com/devInstance/BlazorToolkit/master/docs/USAGE.md
- `HDataGrid`, `GridSettings`, `HSearchBar`: https://raw.githubusercontent.com/devInstance/BlazorToolkit/master/docs/components.md
- Offline stack: https://raw.githubusercontent.com/devInstance/BlazorToolkit/master/docs/offline-tools.md

### Rules

- If this project's own instructions differ from this block, follow the project's.
- Data flow: component → `ServiceReadAsync`/`ServiceSubmitAsync` → `[BlazorService]` service → `IApiContext<T>` (WASM) or repository (server). Don't use `HttpClient` in components or hand-write `isLoading`/`try-catch` around service calls.
- Service methods return `Task<ServiceActionResult<T>>` and wrap their body in `ServiceUtils`. There are two classes with that name; import the one for the host:
  - WASM: `DevInstance.BlazorToolkit.Services.Wasm` → `ServiceUtils.HandleWebApiCallAsync`
  - Server: `DevInstance.BlazorToolkit.Services.Server` → `ServiceUtils.HandleServiceCallAsync`
- Models implement `IModelItem`; list responses are your own class implementing `IModelList<T>` (`DevInstance.WebServiceToolkit.Common.Model`). Page numbers are zero-based.
- Obsolete, don't use: `ModelItem`, `ModelList<T>`, `ExecuteListAsync()`.
- These names are spelled this way in the API: `BoostrapValidationMessage`, and the `sucessAsync:` parameter (but `CallContext<T>.SuccessAsync`).

### Setup (WASM `Program.cs`)

```csharp
using DevInstance.BlazorToolkit.Http;
using DevInstance.BlazorToolkit.Tools;
using DevInstance.LogScope.Extensions;  // package DevInstance.LogScope.NET
using DevInstance.LogScope.Formatters;

builder.Services.AddHttpClient("MyApp", c => c.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress));
builder.Services.AddScoped<IHttpApiContextFactory>(sp =>
    new HttpApiContextFactory(sp.GetRequiredService<IHttpClientFactory>(), "MyApp", "api"));

// One registration per model: IApiContext<T> is NOT registered automatically.
builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpApiContextFactory>().CreateDefault<TodoItem>("todos"));

// Required: ServiceExecutionHostComponent and the offline stack inject IScopeManager.
builder.Services.AddConsoleScopeLogging(DevInstance.LogScope.LogLevel.INFO, new DefaultFormattersOptions());

builder.Services.AddBlazorServices(); // registers the [BlazorService] classes of the CALLING assembly
```

- Server and WASM projects each call `AddBlazorServices()` and register logging. For services in another assembly use `AddBlazorServices(assembly)`.
- `[BlazorService]` is Scoped by default; `[BlazorService(ServiceLifetime.Singleton)]` changes it. A class with interfaces is registered under each interface and **not** under its own type, so inject the interface. A class without interfaces is injected directly.
- `[BlazorServiceMock]` + `AddBlazorServicesMocks()` do the same for mocks.

### Service (WASM)

```csharp
using DevInstance.BlazorToolkit.Http;
using DevInstance.BlazorToolkit.Http.Extensions; // Top, Page, Search, Sort, Query
using DevInstance.BlazorToolkit.Services;
using DevInstance.BlazorToolkit.Services.Wasm;
using DevInstance.BlazorToolkit.Tools;

[BlazorService]
public class TodoService(IApiContext<TodoItem> api) : ITodoService
{
    public Task<ServiceActionResult<TodoList?>> GetItemsAsync(int top, int page, string? search) =>
        ServiceUtils.HandleWebApiCallAsync(async _ =>
        {
            var request = api.Get().Top(top).Page(page).Sort("title", true); // ?top=&page=&sortBy=&asc=
            if (!string.IsNullOrEmpty(search))
                request = request.Search(search);
            return await request.ExecuteAsync<TodoList>();
        });

    public Task<ServiceActionResult<TodoItem?>> GetAsync(string id) =>
        ServiceUtils.HandleWebApiCallAsync(async _ => await api.Get(id).ExecuteAsync());

    public Task<ServiceActionResult<TodoItem?>> AddAsync(TodoItem item) =>
        ServiceUtils.HandleWebApiCallAsync(async _ => await api.Post(item).ExecuteAsync());

    public Task<ServiceActionResult<TodoItem?>> UpdateAsync(TodoItem item) =>
        ServiceUtils.HandleWebApiCallAsync(async _ => await api.Put(item, item.Id).ExecuteAsync());

    public Task<ServiceActionResult<bool>> DeleteAsync(string id) =>
        ServiceUtils.HandleWebApiCallAsync(async _ => await api.Delete(id).ExecuteAsync<bool>()); // endpoint returns true
}
```

- `ExecuteAsync()` reads the response as `T`, `ExecuteAsync<O>()` as `O`. A successful response without a body (204) gives `default`, so `ExecuteAsync<bool>()` gives `false`. Any other body must be JSON of that type.
- `Path`, ids in `Get`/`Put`/`Delete`, and parameter names and values are URL-encoded for you (since 10.8.0). Pass plain values: calling `Uri.EscapeDataString` encodes them twice. `Path("a/b")` is one segment; use `Path("a").Path("b")`. URLs passed to `Create`, `CreateDefault` and `Url` are **not** encoded.
- Add other parameters with `.Path("x")`, `.Parameter("name", value)`, or `.Query(model)`. `.Query` skips nulls and empty strings, comma-joins arrays, and uses property names as they are unless marked `[QueryName("x")]` (`DevInstance.WebServiceToolkit.Http.Query`). Adding the same parameter twice throws.
- Start every request with `Get`/`Post`/`Put`/`Delete`. A context holds one request at a time, so don't run parallel requests on the same instance.
- `.Fragment()` is not implemented and throws.
- To return failures yourself: `ServiceActionResult<T>.Failed("message")`, `.Unauthorized()`, or for a form field `.Failed(new ServiceActionError { ErrorType = ServiceActionErrorType.Validation, PropertyName = nameof(TodoItem.Title), Message = "..." })`.

### Component

```razor
@page "/todos"
@using DevInstance.BlazorToolkit.Components
@using DevInstance.BlazorToolkit.Services
@using DevInstance.BlazorToolkit.Validators
@inherits ServiceExecutionHostComponent
@inject ITodoService Service

<ErrorMessageBanner IsError="IsError" Message="@ErrorMessage" />

<EditForm Model="newTodo" OnValidSubmit="AddAsync">
    <ServiceResultValidationEx @ref="validator" CssProviderType="BootstrapFieldCssClassProvider" />
    <InputText @bind-Value="newTodo.Title" class="form-control" />
    <BoostrapValidationMessage For="@(() => newTodo.Title)" />
    <button type="submit" class="btn btn-primary" disabled="@InProgress">Add</button>
</EditForm>

@foreach (var todo in todos?.Items ?? [])
{
    <div>@todo.Title</div>
}
<ModelDataPager List="todos" InProgress="InProgress" OnPageChanged="LoadAsync" />

@code {
    private TodoList? todos;
    private TodoItem newTodo = new();
    private ServiceResultValidationEx<BootstrapFieldCssClassProvider>? validator;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync(); // required when overriding
        await LoadAsync(0);
    }

    private Task LoadAsync(int page) =>
        this.ServiceReadAsync(
            handler: () => Service.GetItemsAsync(10, page, null),
            success: r => todos = r,
            stateKey: nameof(todos)); // optional: reuses the prerendered result

    private Task AddAsync() =>
        this.BeginServiceCall(ServiceExecutionType.Submitting)
            .DispatchCall(
                handler: () => Service.AddAsync(newTodo),
                success: _ => newTodo = new(),
                error: errors => validator?.DisplayErrors(errors) ?? false) // true = handled, no banner
            .DispatchCall(handler: () => Service.GetItemsAsync(10, 0, null), success: r => todos = r)
            .ExecuteAsync();
}
```

- The base class provides `InProgress`, `IsReading`, `IsSubmitting`, `IsError`, `ErrorMessage`. The `this.` prefix is required: the calls are extension methods.
- For a single write use `this.ServiceSubmitAsync(handler: ..., success: ..., error: ...)`. Pass arguments by name: its parameter order differs from `ServiceReadAsync`, and it has no `stateKey`.
- Failures and exceptions don't throw to the component; they set `IsError`/`ErrorMessage`. The `error` callback isn't called for unauthorized results, which go to `ShowLogin()`.
- Chained `DispatchCall`s run in order and stop at the first failure. `ExecuteAsync(ignoreFailures: true)` runs them all. `ExecuteAsync` returns whether all succeeded.
- `stateKey` must be unique among the components on a page. It needs a concrete list class, not `ExecuteModelListAsync()`.
- Use `enableProgress: false` for background refreshes.
- Instead of inheriting, a page can use `@layout BlazorToolkitPageLayout` (Components package) with `[CascadingParameter] public IServiceExecutionHost? Host { get; set; }` and call `Host.ServiceReadAsync(...)`. The layout shows progress and errors; `stateKey` has no effect there.

### UI components (`DevInstance.BlazorToolkit.Components` package)

- `ErrorMessageBanner`, `PageProgress`, `LoadingProgress`, `DataPager`, `ModelDataPager`, `SortableHeader` need Bootstrap 5 CSS and Bootstrap Icons. `ServiceExecutionHostComponent` shares their namespace but is in the core package.
- If a component renders nothing, check for build warning `RZ10012`: a missing package or `@using` doesn't fail the build.
- For list pages prefer `HDataGrid` to a hand-written `<table>`. Read components.md (above) first. It needs the Bootstrap 5.3 JS bundle, an interactive render mode, the stylesheet `_content/DevInstance.BlazorToolkit.Components/css/blazortoolkit-components.css`, and `@using DevInstance.BlazorToolkit.Components.DataGrid` / `.Search`. It has no script tag to add.

```razor
<HDataGrid TItem="TodoItem" Data="todos" Columns="columns" IsLoading="InProgress"
           OnSort="SortAsync" OnPageChanged="LoadAsync" />
@code {
    // Field = the API's sort key. The grid only raises OnSort/OnPageChanged; your code reloads the data.
    private List<ColumnDescriptor<TodoItem>> columns = new()
    {
        new() { Field = "title", Label = "Title", ValueSelector = x => x.Title },
    };
    private Task SortAsync(HSortableHeaderSortArgs e) { /* e.SortBy, e.IsAscending */ return LoadAsync(0); }
}
```

### Offline (WASM only, opt-in)

Read offline-tools.md (above) before using `AddBlazorOffline`, `AddCacheableSource<T>` or `AddCrudSyncHandler<T>`. Easy to miss:

- Register the factory as `IHttpApiContextFactory` with a base URL, as in Setup. If only the concrete `HttpApiContextFactory` is registered, refresh and sync never reach the server and nothing throws.
- Load `_content/DevInstance.BlazorToolkit/js/blazortoolkit-db.js` and `blazortoolkit-connectivity.js` before `blazor.webassembly.js`, and call `InitializeAsync()` on `IObjectStore` and `IConnectivityService` after `builder.Build()`.
- Increase `DatabaseVersion` whenever you add a store or index.
- `SaveLocal` must keep local records that still have a pending outbox entry, or a background refresh deletes them.

<!-- END DevInstance.BlazorToolkit agent instructions -->
