# Starting a New Solution With This Template

How to get a copy of this repository with your own name in it, and what to decide next. First install the [required tools](development.md#required-tools).

The examples use `Acme` as the new name. Choose one that starts with a capital and only has letters and digits: it becomes part of namespaces, the names of container images and environment variables. For more than one word, use capitals (`AcmeShop`).

## 1. Copy the Repository

Your solution gets its own history, without the one of the template:

```powershell
git clone --depth 1 https://github.com/desic-org/desic.git Acme
cd Acme
Remove-Item -Recurse -Force .git
git init -b main
git add -A
git commit -m "start from the desic template"
```

The commit makes the next step easy to look at, and to undo.

## 2. Replace the Name

"Desic" is in about 900 files, mostly in namespaces. Run this in the folder of the copy, in PowerShell. It replaces the name in every file that git knows except `LICENSE`, also in lowercase and in capitals, and renames the two files that have it in their name. It also gives your solution an id of its own for the [user secrets](development.md#secrets), otherwise it shares its passwords with the template.

```powershell
$name = "Acme"

$bytesAsText = [Text.Encoding]::GetEncoding(28591) # keeps every other byte of a file the same
foreach ($file in git grep -lIi desic -- ":!LICENSE") {
    $path = Join-Path $PWD $file
    $text = $bytesAsText.GetString([IO.File]::ReadAllBytes($path))
    $text = $text -creplace "Desic", $name -creplace "desic", $name.ToLowerInvariant() -creplace "DESIC", $name.ToUpperInvariant()
    [IO.File]::WriteAllBytes($path, $bytesAsText.GetBytes($text))
}
foreach ($file in git ls-files "*desic*" "*Desic*") {
    git mv $file ($file -creplace "Desic", $name -creplace "desic", $name.ToLowerInvariant())
}

$props = Join-Path $PWD "Directory.Build.props"
[IO.File]::WriteAllText($props, ([IO.File]::ReadAllText($props) -replace "(?<=<SharedUserSecretsId>)[^<]+", (New-Guid)))
```

`git grep -i desic` should now only find `LICENSE`. Then put the `using` lines in alphabetical order again, because the new name can have another place in it, and the workflow checks that order:

```powershell
dotnet format Acme.slnx
```

## 3. Check the Copy

Create the passwords for the tests, and run everything once. The tests need Docker, unless you use a [local SQL Server](../test/Testing.Integration/README.md#local) for them.

```powershell
./tools/create-user-secrets.ps1
dotnet build Acme.slnx
./tools/dotnet-format-verification.ps1
dotnet test
cd src/web
npm ci
npm run lint
npm test
cd ../..
```

Everything should pass. The migrations stay valid, so there is no need to create them again. Commit this, start the application as in [Running The Application](development.md#running-the-application), and delete this document, with its lines in `README.md` and `Acme.slnx`.

Only one AppHost can run at a time on a computer, also when they are of different solutions, because its ports are always the same. To run both, change the ports in the `launchSettings.json` of the Api, the Bff and the AppHost, and the one of Keycloak (`Keycloak:Port`).

## 4. Decide What You Need

| Topic | What to do |
|---|---|
| License | You may use this template for anything, also for something that isn't open source, but its copyright notice and license text have to stay with your copy. So rename `LICENSE`, e.g. to `LICENSE-TEMPLATE`, and choose your own license, or none. Then change the chapter License in `README.md`, but keep what it says about the data files. |
| Database | Choose SQL Server or Sqlite with the setting `DbProvider`, or [add another provider](architecture.md#adding-a-database-provider). Every migration has to be added for each provider that you keep. |
| Signing in | Nothing for development. For everything else choose an identity provider, see [Authentication](authentication.md). |
| Registering | Everyone with a valid token of the identity provider can register, and has no permissions then. Decide there who can get a token. |
| Texts for other developers | The general text of the OpenAPI document is in [OpenApiGeneralInformation](../src/Api/Common/OpenApiGeneralInformation.cs). |
| Look of the site | The name in the header and the colors are in [App.tsx](../src/web/src/app/App.tsx) and `index.css`, see the [readme of the frontend](../src/web/README.md). |
| Workflow | [build-test-publish.yml](../.github/workflows/build-test-publish.yml) runs for each pull request to `main`, and needs no settings or secrets in GitHub. |
| Deployment | See [Deployment](deployment.md). |

Then [add your first entity](new-entity.md).

## What Is Only an Example

Nothing has to be removed. The solution itself uses its users, roles, permissions, people, entity types, labels and processes: they decide who may do something, and record who did it.

The table `Tags` isn't used by any use case, and is the easiest one to remove. The countries can't be removed on their own, because the time zones refer to them.

As long as your solution was never deployed, recreate the migration `Initial` after removing something, instead of adding one (see [New Migration](new-entity.md#new-migration)).
