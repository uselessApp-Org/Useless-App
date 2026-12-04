# Useless-App
Welcome to Useless App we hope you find **no real information** while using our application!

![UselessAppLogo](/UselessApp/wwwroot/favicon.png "Useless App Logo")

## Versioning Practices
1. Ensure your local main is up to date
2. Create a new branch in the following format from main(usually):
   * Title it something that represents the task
3. Do your work
4. Create a pull-request on Github
   * Fill out the PR Template
5. Make changes if required, merge once approved

## Setting up the Environment
1. Ensure you have .Net 9.0 installed
   * `dotnet --version`
   * If you don't have the correct version run
   * `winget install Microsoft.DotNet.SDK.9`
2. Create the solution file if you need to
   * `dotnet new sln --name UselessApp --format sln`
3. Ensure you have the required NuGet Dependencies
   * `dotnet restore UselessApp/`
4. Build the project
   * `dotnet build UselessApp/`
5. Run the project with live updates
   * `dotnet watch --project UselessApp/`

## User Secrets Set-up
Your user secrets in VS Code should have all of these fields. If you are not using VS Code we are sure this info will still be useful.

**These secrets are necessary to local host.**

Contact someone from the Useless App team to get the strings needed to replace the `Replace Me's`


```json
{
  "MongoDB:DatabaseName": "REPLACE ME",
  "MongoDB:ConnectionString": "REPLACE ME",
  "Google:ClientSecret": "REPLACE ME",
  "Google:ClientId": "REPLACE ME",
  "Gemini:ApiKey": "REPLACE ME",
  "DictionaryAPI:ApiKey": "REPLACE ME",
  "RandomCoords:ApiToken": "REPLACE ME",
  "MovieAPI:ApiKey": "REPLACE ME"
}
```

## Useless App Tests
See ReadMe in `\tests`

## How to Use Themes
We have UI themes that you can subscribe too take the following for example

These are located in `\wwwroot\app.css`
```
:root[data-theme=coffee] {
  color-scheme: light;
  --ink: #49372d;
  --muted: #8a7564;
  --line: #e4d7c7;
  --paper: #faf5ec;
  --green: #795338;
  --surface: #fffcf6;
  --field: #f8f0e5;
  --sidebar: #37271e;
  --sidebar-text: #dcc4aa;
  --accent: #edd2ac;
  --accent-ink: #37271e;
  --hero: #efe1ca;
  --art-line: #d4bda1;
  --art-shadow: #ddc4a3;
  --button-text: #fff;
  --emphasis: #795338;
}
```

In the `.css` you create for your blazor components use `--ink` inplace of a color this will allow your components to update with the theme selection