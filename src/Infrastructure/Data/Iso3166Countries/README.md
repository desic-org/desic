# ISO 3166 countries

The countries of the table `Iso3166Countries`. The files are embedded in the Infrastructure assembly, read by [Iso3166CountriesReader.cs](Iso3166CountriesReader.cs), and used to seed the table.

| File | Content |
|---|---|
| [codeMappings.json](codeMappings.json) | the codes: two letters, three letters and a number |
| [territories.json](territories.json) | the names in English |

The codes are those of ISO 3166-1, but the names are not. They are the normal English names of Unicode, e.g. "Bolivia" instead of "Bolivia, Plurinational State of". Browsers get their names from the same source. For a few countries the file also has another name, e.g. "Hong Kong" (`HK-alt-short`) next to "Hong Kong SAR China" (`HK`). These aren't used.

## Source

[unicode-org/cldr-json](https://github.com/unicode-org/cldr-json), version [49.1.0](https://github.com/unicode-org/cldr-json/tree/49.1.0) (downloaded 2026-12-28), unchanged: `cldr-json/cldr-core/supplemental/codeMappings.json` and `cldr-json/cldr-localenames-full/main/en/territories.json`.

## Which codes are countries

The files also have codes that aren't countries. The reader only takes a code of two letters with:

- a name. Former countries have none, e.g. Burma (`BU`), which has the same number as Myanmar (`MM`).
- a number. Ascension Island (`AC`) has none.
- a number below 900. The ones from 900 are for private use, e.g. Kosovo (`XK`).

These are the 249 countries of ISO 3166-1.

The reader makes the codes lowercase, and replaces the curly apostrophe of "Côte d’Ivoire" by a straight one. Otherwise searching for `d'Ivoire` finds nothing, because a keyboard has the straight one.

## License

The files have a license of their own, Unicode-3.0, and not the one of this repository. It is in [LICENSE.txt](../CldrLocales/LICENSE.txt), in the folder of the locales, which come from the same source. It has to stay with the files, and is embedded in the same assembly.

## Updating

Update the [locales](../CldrLocales/README.md#updating) at the same time, from the same version, because they share the license.

1. Replace the two json files with the ones of the [latest release](https://github.com/unicode-org/cldr-json/releases), without changing them.
2. Update the version above.
3. Run the tests. The number of countries should only change when ISO 3166-1 does. Some tests also expect the names of a few countries.

Existing databases get the new list with the next run of the [DbUpdater](../../../Infrastructure.Tools.DbUpdater/README.md#seeding). A country that is no longer in the files is soft deleted.
