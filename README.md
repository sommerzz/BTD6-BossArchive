# Boss Archive

MelonLoader-mod for Bloons TD 6 på Windows. Bygget mot spillet som er installert på denne maskinen, med MelonLoader 0.7.2 og BTD6 Mod Helper 3.6.15.

## Slik spiller du

1. Legg BossArchive.dll i BloonsTD6/Mods sammen med Btd6ModHelper.dll og start spillet på nytt.
2. Gå til **Events → Boss Challenge → Boss Archive**. Knappen ligger øverst til venstre for midten av skjermen.
3. Velg en kategori. Knappene for år og boss blar gjennom filtrene. Bruk musehjulet eller pilene for å bytte side.
4. Trykk på raden for å se reglene eller **Select** for å velge med én gang. Du kommer tilbake til den vanlige Boss Challenge-skjermen.
5. Velg Normal eller Elite og start et nytt forsøk. Spillets vanlige lagringsplasser og spørsmål om overskriving gjelder fortsatt. «Clear selection» tømmer arkivvalget.

### Hvilke regler følger med?

| Fane | Antall ved bygging | Grunnlag |
| --- | ---: | --- |
| Event rules | 19 | Første fane. BTD6 Open Data har egne metadata for både Normal og Elite. |
| Recreated | 232 | Rekonstruksjoner fra Bloons Wiki. Tårn, oppgraderinger, økonomi og modifikatorer der dataene finnes. Spesialrunder og enkelte regler kan avvike. |
| Map only | 35 | Boss og kart med vanlige Boss Challenge-regler. Ingen ukespesifikke modifikatorer. |

Arkivet bruker lokal tid og summerer antall registrerte poengsummer for Normal og Elite. Manglende tall markeres som ukjente. Spillet bruker dagens balanse, helter og bossmekanikk. Modden oppretter lokale Boss Challenges. Tidligere rangeringer og ukepremier kan ikke hentes gjennom arkivet.

Fra versjon 1.0.1 tolkes 0 i wikiens oppgraderingsgrenser som en sti uten egen grense. For eksempel gir 0-2-0 på Banana Farm i Resort-eventet 4. januar 2025 grensene 5-2-5. De vanlige reglene for kombinasjon av oppgraderinger gjelder fortsatt. Tårn med et maksimalt antall beholder også denne grensen.

For sju eldre eventer har wikien egne rundesett i lenker eller verktøytips. Modden ser etter dem i spillet. Hvis chimpsbloonarius mangler, forsøker den chimpsboss. Hvis et rundesett ikke kan lastes, beholdes vanlige Boss Challenge-runder og MelonLoader logger en advarsel. Dreadbloon 20. mai og Bloonarius 27. mai 2023 har tomt poengfelt på wikien og vises med ukjent poengtype.

For privat co-op må alle ha samme modversjon og velge samme oppføring og vanskelighetsgrad før de oppretter eller blir med i et rom via **Co-op**. Den vanlige lobbyen synkroniserer ikke arkivvalget. Unngå å endre kart eller boss i lobbyen. Privat co-op og skjermbildene er ikke verifisert i et spill i gang.

## Data

- [BTD6 Open Data](https://btd6data.com/bosses) leverer historikken og lagrede metadata fra Ninja Kiwi. [Diamondback #9](https://btd6data.com/boss/Diamondback9_mx9p70l0) brukes som kontroll.
- De eldre datoene og kartene kommer fra nettstedets historikktabell. [Bloons Wiki](https://www.bloonswiki.com/Event_history:Boss_Bloon_Event) er tilleggskilde for 2021–2025. Årssidene er lest som tabeller og omgjort til spillverdier. Phayze #28 manglet kart og er koblet til Streambed etter [denne ukeguiden](https://www.youtube.com/watch?v=JTsALD9Egkk).
- Arkivet er komprimert i DLL-en. Modden sjekker etter avsluttede events første gang bossmenyen vises. Sett AutoRefresh til false under [BossArchive] i UserData/MelonPreferences.cfg for bare å bruke manuell oppdatering. Nye oppføringer lagres i UserData/BossArchive.json. Nettstedets datagrensesnitt kan endre seg.
- Modden henter grafikk fra det installerte spillet via Mod Helper. Ingen spillgrafikk følger med.

## Bygg og verifisering

Kjør fra repoets rot i PowerShell 7. Byggeskriptet har parametrene Game, Compiler og Runtime hvis du bruker andre stier. Standardoppsettet bruker Roslyn fra Visual Studio 2022 Build Tools og .NET 6.0.36.

```powershell
.\build.ps1
.\tools\verify.ps1
.\tools\verify.ps1 -Online
```

Resultatet ligger i bin/BossArchive.dll. Testene leser dataene fra DLL-en og sjekker innhold, sortering, kategorier, tårngrenser, spesialrunder og forskjeller mellom Normal og Elite. Bruk `-Binary` med en absolutt filsti for å teste en installert kopi. Online-testen henter et manglende event og sjekker at mellomlageret kan leses på nytt.

For å hente grunnlagsfilene på nytt med Node.js 22 eller nyere, kjør `node tools/catalog.mjs .cache --download`. Ta vare på archive.json før en fremtidig regenerering, siden kildene viser et begrenset tidsrom. Nyere eventer som allerede er lagret på maskinen, hentes fra mellomlageret ved oppstart.
