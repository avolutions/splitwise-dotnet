# Updates the Splitwise OpenAPI spec. Arguments are passed on, e.g. .\eng\update-spec.ps1 --ref main
dotnet run (Join-Path $PSScriptRoot 'update-spec.cs') -- @args
exit $LASTEXITCODE
