# Boss Archive

MelonLoader-mod for Bloons TD 6 på Windows. Bygget mot spillet som er installert på denne maskinen, med MelonLoader 0.7.2 og BTD6 Mod Helper 3.6.15.

## Slik spiller du

1. Legg BossArchive.dll i BloonsTD6/Mods sammen med Btd6ModHelper.dll og start spillet på nytt.
2. Gå til **Events → Boss Challenge → Boss Archive**. Knappen ligger øverst til venstre for midten av skjermen.
3. Velg en kategori. Knappene for år og boss blar gjennom filtrene. Bruk musehjulet eller pilene for å bytte side.
4. Trykk på raden eller **Select**. Velg **Normal** eller **Elite** til høyre. **Rules** viser spillets egen Challenge Rules-skjerm med reglene for den valgte varianten. **Show scoring** viser konkurranseform og antall registreringer. Begge variantene kan spilles uten poengvisning.
5. Velg **Start** eller **Co-op** i panelet. Hvis du lukker arkivet med et aktivt valg, åpner **Start Boss Challenge** arkivet igjen. **Clear selection** går tilbake til vanlig Boss Challenge. Spillets vanlige lagringsplasser og spørsmål om overskriving gjelder fortsatt.

Heltevalget ligger til venstre for **Co-op**, med Double Cash og Fast Track til høyre for **Start** når spillet gjør dem tilgjengelige.

Fra 1.1.2 husker arkivet hvor du var når du åpner en undermeny. Bruk **Back** for å gå tilbake gjennom spillets menyer. Når du forlater den siste undermenyen, vises arkivet med samme side, filtre, boss og vanskelighetsgrad. Avbryter du en dialog om overskriving, blir du i arkivet. Starter du en kamp eller går til spillets hovedmeny, slettes returpunktet.

### Nye bosser

Modden sjekker BTD6 Open Data første gang du åpner **Boss Challenge** og deretter når menyen er åpen og minst 30 minutter har gått. **Refresh** sjekker med én gang. Ved nettfeil eller ufullstendige data prøver modden igjen etter to minutter mens menyen er åpen. Sett `AutoRefresh = false` under `[BossArchive]` i `UserData/MelonPreferences.cfg` for bare manuell oppdatering.

Et event kommer inn etter at det er avsluttet og begge regelsettene er tilgjengelige. Nye oppføringer lagres på PC-en i `BloonsTD6/UserData/BossArchive.json` og leses inn ved neste oppstart, også uten nett. Filen opprettes ved første tillegg. Historikken fra datakilden er begrenset, så det kan bli hull ved lange opphold. En helt ny bosstype eller et nytt kart krever også en spillversjon som støtter det.

### Belønninger

**Rewards** er av som standard. Slå det på før du starter for å få premier når du beseirer hvert bossnivå i et nytt arkivforsøk. Innstillingen lagres på PC-en. Premier kan påvirke den innloggede profilen. Bruk en egen testprofil hvis du vil holde hovedprofilen uendret.

Arkivet har ingen komplett historisk premieliste per uke. Tabellen følger [vanlige premier for Boss Bloon Event](https://bloons.fandom.com/wiki/Boss_Bloon#BTD6_(Boss_Bloon_Event)). MM betyr Monkey Money. Et Insta-tårn trekkes tilfeldig fra angitt nivå.

| Nivå | Normal | Elite |
| --- | --- | --- |
| 1 | 50 MM | 100 MM |
| 2 | 50 MM | 100 MM |
| 3 | 75 MM, MOAB Mine | 150 MM, 5 pokaler, Cash Drop |
| 4 | 100 MM, 5 pokaler, Banana Farmer, T2 Insta | 200 MM, 15 pokaler, Super Monkey Storm, T3 Insta |
| 5 | 125 MM, 25 pokaler, Tech Bot, T3 Insta, medalje | 250 MM, 50 pokaler, Monkey Boost, T4 Insta, elitemedalje |

Når et Collection Event er aktivt ved start og på nivå 5, legges 35 eller 70 samleobjekter til. Modden bruker spillets belønningssystem. Den sender ingen historiske poeng og gir ingen plasseringspremier. Spilltjenesten avgjør om pokaler og andre nettbaserte premier blir registrert.

Modden registrerer utdelinger lokalt i `UserData/BossArchiveClaims` per profil, event, vanskelighetsgrad og nivå. Et grønt merke viser at modden har behandlet nivået. Et utropstegn betyr at utdelingen ble avbrutt og ikke gjentas automatisk. Registreringene synkroniseres ikke mellom maskiner. Lasting av en tidligere lagret Boss Challenge gjenoppretter ikke arkivvalget.

### Hvilke regler følger med?

| Fane og merke | Antall ved bygging | Grunnlag |
| --- | ---: | --- |
| Bosses · Event rules | 19 | Vises først. BTD6 Open Data har egne metadata for både Normal og Elite. |
| Bosses · Recreated | 232 | Rekonstruksjoner fra Bloons Wiki. Tårn, oppgraderinger, økonomi og modifikatorer der dataene finnes. Spesialrunder og enkelte regler kan avvike. |
| Map only | 35 | Boss og kart med vanlige Boss Challenge-regler. Ingen ukespesifikke modifikatorer. |

Arkivet bruker lokal tid og summerer antall registrerte poengsummer for Normal og Elite der tallene finnes. Spillet bruker dagens balanse, helter og bossmekanikk. Modden oppretter lokale Boss Challenges. Rammene hentes fra innlastede topplister. Når disse ikke er i minnet, bruker modden avrundede rammer fra spillets øvrige menyer.

Fra versjon 1.0.1 tolkes 0 i wikiens oppgraderingsgrenser som en sti uten egen grense. For eksempel gir 0-2-0 på Banana Farm i Resort-eventet 4. januar 2025 grensene 5-2-5. De vanlige reglene for kombinasjon av oppgraderinger gjelder fortsatt. Tårn med et maksimalt antall beholder også denne grensen.

For sju eldre eventer har wikien egne rundesett i lenker eller verktøytips. Modden ser etter dem i spillet. Hvis chimpsbloonarius mangler, forsøker den chimpsboss. Hvis et rundesett ikke kan lastes, beholdes vanlige Boss Challenge-runder og MelonLoader logger en advarsel. Dreadbloon 20. mai og Bloonarius 27. mai 2023 har tomt poengfelt på wikien og vises med ukjent poengtype.

For privat co-op må alle ha samme modversjon og velge samme oppføring og vanskelighetsgrad før de oppretter eller blir med i et rom via **Co-op**. Den vanlige lobbyen synkroniserer ikke arkivvalget. Unngå å endre kart eller boss i lobbyen. Privat co-op og skjermbildene er ikke verifisert i et spill i gang.

## Data

- [BTD6 Open Data](https://btd6data.com/bosses) leverer historikken og lagrede metadata fra Ninja Kiwi. [Diamondback #9](https://btd6data.com/boss/Diamondback9_mx9p70l0) brukes som kontroll.
- De eldre datoene og kartene kommer fra nettstedets historikktabell. [Bloons Wiki](https://www.bloonswiki.com/Event_history:Boss_Bloon_Event) er tilleggskilde for 2021–2025. Årssidene er lest som tabeller og omgjort til spillverdier. Phayze #28 manglet kart og er koblet til Streambed etter [denne ukeguiden](https://www.youtube.com/watch?v=JTsALD9Egkk).
- Grunnarkivet er komprimert i DLL-en. Nettstedets datagrensesnitt kan endre seg.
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
