# UselessApp Tests

Run from the repository root with the .NET 9 SDK installed:

```powershell
dotnet test UselessApp.sln
```

Stop a running development server before rebuilding if Windows reports locked files. The tests use local logic, mocks, component rendering, and an in-memory HTTP server; they do not require real account or API credentials.

| Project | Coverage |
| --- | --- |
| `UselessApp.UnitTests` | Should be your tests for C# stuff |
| `UselessApp.ComponentsTests` | Should test that your blazor components are working as intended |
| `UselessApp.IntegrationTests` | These tests should be testing interactions with the database or API's |

To run one project:

```powershell
dotnet test tests/UselessApp.UnitTests/UselessApp.UnitTests.csproj
```

Browser JavaScript, visual layout, and real external-service access require separate browser checks.
