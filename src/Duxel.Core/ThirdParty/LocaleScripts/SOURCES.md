# Text locale script data

The embedded `locale-scripts.bin.gz` combines Unicode 16.0.0 character script
assignments and CLDR 46.1 default scripts for language and region tags.

| Input | Pinned source |
| --- | --- |
| `Scripts.txt` | https://www.unicode.org/Public/16.0.0/ucd/Scripts.txt |
| `PropertyValueAliases.txt` | https://www.unicode.org/Public/16.0.0/ucd/PropertyValueAliases.txt |
| `likelySubtags.json` | https://raw.githubusercontent.com/unicode-org/cldr-json/46.1.0/cldr-json/cldr-core/supplemental/likelySubtags.json |

Regenerate with `python scripts/generate-text-locale-scripts.py <input-directory> src/Duxel.Core/ThirdParty/LocaleScripts/locale-scripts.bin.gz`.
The generator checks each input's SHA-256 before it writes the resource.
The Unicode License V3 appears in `Duxel.Core.ThirdPartyNotices.txt`.
