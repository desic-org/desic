Push-Location "$PSScriptRoot/.." # so this can be run from any directory
try {
    dotnet format Desic.slnx --verify-no-changes
}
finally {
    Pop-Location
}
exit $LASTEXITCODE # otherwise it is 0 for whoever starts this script, also when the format is not right
