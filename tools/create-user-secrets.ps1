# creates the database passwords in the user secrets shared by all projects, which are used by the tests and by projects started without the AppHost
# existing ones are kept unless -Force is used; then run the DbUpdater, which gives the users of a local sql server database their new passwords
# the ones with the previous names (...:ConnectionBehavior:Password) also stay, because older versions still use them
param([switch]$Force)

$project = "$PSScriptRoot/../src/Api"
$existing = dotnet user-secrets list --project $project
if ($LASTEXITCODE -ne 0) { throw "The user secrets could not be read: $existing" }
foreach ($user in "Api", "Initialization", "Migrations") {
    $key = "Databases:Application:SqlServer:${user}:Password"
    if (!$Force -and ($existing -match "^$key = .+")) {
        "Kept: $key"
        continue
    }
    # not as an argument, because others on the same computer can see those
    @{ $key = (New-Guid).ToString() } | ConvertTo-Json | dotnet user-secrets set --project $project | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "The user secret could not be stored: $key" }
    "Created: $key"
}
