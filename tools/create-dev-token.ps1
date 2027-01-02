# creates an access token that only a locally running api accepts and stores it in the user secrets for use by the .http files in src/Api
# the same name always identifies the same user, so use different names to test with multiple users
# -Claim adds claims (values can't contain a double quote), e.g. the profile values the api reads: -Claim "name=Dev Eloper","email=dev@desic.test","email_verified=true"
param([string]$Name = "dev", [string[]]$Claim = @())

if ($Claim | Where-Object { $_ -match '"' }) { throw "A claim can't contain a double quote (Windows PowerShell 5.1 would split the argument)" }

$project = "$PSScriptRoot/../src/Api"
$claimArguments = $Claim | ForEach-Object { "--claim", $_ }
$token = dotnet user-jwts create --project $project --name $Name --audience desic-api @claimArguments --output token
if ($LASTEXITCODE -ne 0) { throw "The token could not be created: $token" }
dotnet user-secrets set "HttpFile:AccessToken" $token --project $project | Out-Null
if ($LASTEXITCODE -ne 0) { throw "The token could not be stored in the user secrets" }
$token
