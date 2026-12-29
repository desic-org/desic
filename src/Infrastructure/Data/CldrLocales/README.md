# CLDR locales

The locales a person can choose, e.g. `nl-NL`. The files are embedded in the Infrastructure assembly and read by [CldrLocalesReader.cs](CldrLocalesReader.cs) at the first use. They aren't in the database.

| File | Content |
|---|---|
| [availableLocales.json](availableLocales.json) | the locales that have data |
| [defaultContent.json](defaultContent.json) | the locales that are the default for their language, e.g. `de-DE` for `de`, which aren't in the first file |
| [LICENSE.txt](LICENSE.txt) | their license, Unicode-3.0. It has to stay with the files, so it is embedded too |

Only the ones with a region are used: `nl-NL`, but not `nl`.

## Source

[unicode-org/cldr-json](https://github.com/unicode-org/cldr-json), version [49.1.0](https://github.com/unicode-org/cldr-json/tree/49.1.0) (downloaded 2026-12-28), unchanged: `cldr-json/cldr-core/availableLocales.json`, `cldr-json/cldr-core/defaultContent.json` and `LICENSE`.

## Updating

Update the [countries](../Iso3166Countries/README.md#updating) at the same time, from the same version, because they use the license in this folder.

1. Replace the two json files with the ones of the [latest release](https://github.com/unicode-org/cldr-json/releases), without changing them. Replace `LICENSE.txt` if the license changed.
2. Update the version above.
3. Run the tests and change the expected count.

People who have a locale that is no longer in the files keep it, but nobody can choose it anymore.
