if (!(Get-Command ReportGenerator -ErrorAction SilentlyContinue)) { throw "ReportGenerator is not installed, see test/README.md" }

Push-Location "$PSScriptRoot/.." # so this can be run from any directory (also needed for global.json, which configures the test runner)
try {
    if (Test-Path TestResults) { Remove-Item TestResults -Recurse -Force -ErrorAction Stop } # results of previous runs would be merged into the report
    dotnet test --solution Desic.slnx -- --coverage --coverage-output-format cobertura --coverage-settings code-coverage.runsettings --report-xunit-trx --results-directory TestResults
    $exitCode = $LASTEXITCODE
    ReportGenerator -targetdir:coverage-report -reports:"TestResults/**.cobertura.xml" # also after failed tests
    if ($exitCode -eq 0) { $exitCode = $LASTEXITCODE }
}
finally {
    Pop-Location
}
exit $exitCode # otherwise it is 0 for whoever starts this script, also when tests failed
