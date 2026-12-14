# IANA time zones

[zone.tab](zone.tab) is embedded in the Infrastructure assembly and used to seed the `IanaTimeZones` table: the time zones a person can choose, each with its country and, where a country has several, a comment. `UTC` isn't in the file, the code adds it.

## Source

[zone.tab](https://data.iana.org/time-zones/tzdb/zone.tab) of the [IANA time zone database](https://www.iana.org/time-zones), version 2026f (downloaded 2026-12-13), unchanged. It is in the public domain.

`zone1970.tab` is the newer file, but it leaves out time zones that had the same time as another one since 1970, such as Europe/Amsterdam.

## Updating

About once a year a name is added or changed.

1. Replace `zone.tab` with the latest one, without changing it.
2. Update the version above. It is in <https://data.iana.org/time-zones/tzdb/version>.
3. Run the tests and change the expected count. They also check that every country code is a seeded country.
4. Seed existing databases with the method `Full` (`Databases:Application:Seeding:IanaTimeZones:Method`). The default, `Fast`, skips a table that already has records.

A time zone that is no longer in the file is soft deleted: nobody can choose it anymore, but people who have it keep it.

## Dependencies

The countries are seeded first. A time zone with a country that isn't there makes seeding fail. Without any countries, because seeding them is disabled (`Databases:Application:Seeding:Iso3166Countries:Enabled`), the time zones have no country. When seeding the time zones themselves is disabled, nobody can choose a time zone.
