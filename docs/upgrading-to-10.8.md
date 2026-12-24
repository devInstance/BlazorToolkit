# Upgrading to BlazorToolkit 10.8

10.8.0 changes how request URLs are built. Upgrade the package and change your calls **in the same commit**: the old code still compiles against the new package, but values you encode yourself are encoded twice (`a&b` reaches the server as `a%26b`).

## What changed

| Call | Before 10.8 | Since 10.8 |
|---|---|---|
| `.Parameter(name, value)`, `.Query(model)`, `.Search()`, `.Sort()`, `ApiUrlBuilder.Query()` | written as they are | name and value URL-encoded |
| `.Path(x)`, `ApiUrlBuilder.Path(x)`, and the id in `.Get(id)`, `.Put(item, id)`, `.Delete(id)` | written as they are | encoded as **one** segment, so `/` becomes `%2F` |
| URL given to `Create<T>()`, `CreateDefault<T>()`, `.Url()`, `ApiUrlBuilder.Create()` | written as it is | unchanged: still not encoded |
| `model.ToQueryString()` | encoded | unchanged |
| Successful response without a body (204) | failed with a JSON error | succeeds with `default` (`null`, `false`, `0`) |

Commas are encoded too: `.Query(model)` sends arrays as `a%2Cb`. ASP.NET Core decodes that before binding, so servers need no change. Tests that compare URLs do.

## Steps

1. Set `DevInstance.BlazorToolkit` and `DevInstance.BlazorToolkit.Components` to 10.8.0 in every project.
   - Direct references to `Microsoft.AspNetCore.*`, `Microsoft.Extensions.*` and `Microsoft.EntityFrameworkCore*` must be 10.0.16 or later, and `DevInstance.LogScope*` 10.1.1 or later; older ones fail restore with `NU1605` or `NU1107`.
   - From before 10.6.0: the UI components moved to `DevInstance.BlazorToolkit.Components`. Add that package if you use them; without it the build only warns (`RZ10012`) and they disappear from the page.
2. Find values that are already encoded:

   ```bash
   git grep -nE "EscapeDataString|UrlEncode" -- "*.cs" "*.razor"
   ```

   Follow helper methods that wrap these calls, too. For each hit, look at where the result goes:
   - into `.Parameter()`, `.Path()`, `.Search()`, `.Sort()`, `.Query()`, or the id of `.Get()`/`.Put()`/`.Delete()`: **remove the encoding**;
   - into a URL string (`Create<T>($"api/x/{id}")`, `HttpClient.GetAsync($"...")`, `NavigateTo($"...")`): **keep it**.
3. Find paths with several segments, and split them (`.Path("a").Path("b")`):

   ```bash
   git grep -nE "\.(Path|Get|Put|Delete)\([^)]*/" -- "*.cs" "*.razor"
   ```

   Also check variables that may contain a `/`.
4. Remove workarounds for empty responses if you like; returning a JSON body still works.
5. Update the [agent instructions block](agent-instructions.md) if your `AGENTS.md` or `CLAUDE.md` has it.

## Check

Search for `a&b #1/2+3%` in a list page and look at the request in the browser's network tab. It must contain `a%26b%20%231%2F2%2B3%25`. If you see `%2526`, a value is still encoded twice.
