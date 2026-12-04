# Useless-App
Welcome to Useless App we hope you find **no real information** while using our application!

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

These secrets are necessary to local host.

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