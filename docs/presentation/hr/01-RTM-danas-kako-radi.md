# RTM danas – kako radi

Dec 19, 2026 · @Matija Belancic

RTM (IFSS.ReportTemplateManager) je alat u kojem administratori izvješća opisuju regulatorna izvješća za HANFA-u kao podatke, testiraju ih i objavljuju, kako bi banke i osiguravatelji mogli predavati izvješća prema njima. Ovaj opis temelji se na pregledu demo sustava 19. prosinca 2026.

## Što RTM radi

RTM je alat za **dizajn** izvješća: u njemu se definira *što* banke moraju izvijestiti. Samu predaju izvješća banke obavljaju kroz portal EWP, koji je izvan RTM-a.

| Mogućnost | Što korisnik radi | Ekran |
| --- | --- | --- |
| Definicija izvješća | Šifra, naziv, učestalost (npr. godišnje), rok (npr. 3 mjeseca nakon kraja razdoblja), tko mora izvještavati | Administracija |
| Dizajn obrazaca | Slaže tablice od redaka i stupaca; za svaku ćeliju određuje tip, obaveznost i dopuštene vrijednosti | Dizajner obrasca |
| Poslovna logika | Izračunata polja, uvjetna polja i pravila provjere | Kartice u dizajneru obrasca |
| Zajednički rječnik | Šifrarnici, dimenzije i metrike (npr. valuta, pozicija, iznos) | Data Dictionary |
| Odredište podataka | Skladišta (tablice u bazi) i mapiranje svake ćelije u njih | Warehouses, Mapper |
| Testiranje | Unos ili uvoz probnih podataka i pokretanje pravila | Test report |
| Objava | Provjera konfiguracije, zatim objava u interno okruženje, sandbox i produkciju | Validation and publish management |
| Prava pristupa | Po izvješću: tko smije mijenjati strukturu, a tko formule | Prava |

Referentni primjer je izvješće **MOD\_T** (godišnje izvješće mirovinskog osiguravajućeg društva). Verzija 3.0 ima 9 obrazaca: fiksne tablice, npr. Pasivu, i otvorene tablice, npr. popis vrijednosnih papira.

## Tijek dizajna izvješća

*Diagram: Izvješće prolazi 11 koraka prije nego ga banke mogu koristiti (tijek dizajna izvješća u RTM-u · 11 koraka)*

- **Koraci 1–2** su zajednička priprema koju podatkovni tim radi jednom po području.
- **Koraci 3–7** su svakodnevni posao administratora izvješća. Prije uređivanja obrazac se mora zaključati (*Check in*).
- **Korak 8** je jedina točka u kojoj se otkrivaju strukturne greške. Ako ih ima, rad se vraća na dizajn obrazaca.
- **Koraci 9–11** objavljuju istu verziju redom u tri okruženja.

## Kako je izvješće građeno

Izvješće ima pet razina. Samo najniža razina, ćelija, sadrži vrijednost.

| Razina | Primjer (MOD\_T) | Što sadrži |
| --- | --- | --- |
| Izvješće | MOD\_T – godišnje izvješće mirovinskog osiguravatelja | Učestalost, rok, administrator, obveznici izvještavanja |
| Verzija izvješća | 3.0.0, vrijedi od 01.01.2026. | Izvještajno razdoblje, status (Nacrt → Spremno za objavu → Objavljeno) |
| Obrazac | MOD\_IFP – izvještaj o financijskom položaju | Ima vlastitu verziju i status, odvojeno od verzije izvješća |
| Tablica | Pasiva (fiksna) ili popis vrijednosnih papira (otvorena) | Retci, stupci, napomene (npr. valuta EUR) |
| Ćelija | R0010C0020 = redak R0010 × stupac C0020 | Tip (decimalni broj, vrijednost iz šifrarnika…), obaveznost, format |

**Fiksne i otvorene tablice:**

- **Fiksna tablica** ima unaprijed zadane sve retke: R0010 *Kapital i rezerve*, R0020 *Upisani kapital* itd.
- **Otvorena tablica** definira samo stupce. Banka dodaje jedan redak po stavci, npr. po vrijednosnom papiru, a redak je označen ISIN-om.

**Verzije:**

- Broj verzije ima tri dijela (npr. 3.0.0).
- Nova glavna verzija (2.x → 3.x) obično znači novo izvještajno razdoblje.
- Nova verzija nastaje na temelju prethodne (*Based on version*).
- Obrasci se verzioniraju zasebno. Zato zaslon *Obrasci* upozorava: „Report contains older form versions”.

**Kako su dijelovi povezani:**

- Ćelije za dopuštene vrijednosti koriste šifrarnike iz rječnika podataka.
- Pravila se pozivaju na ćelije.
- Mapper povezuje svaku ćeliju sa stupcem u skladištu, kako bi predani podaci završili u analitičkoj bazi.

## Provjera i objava

Objava se pokreće sa zaslona *Validation and publish management* i ima četiri koraka:

1. **Provjera konfiguracije.** Gumb *Validate*; greške su navedene po kategoriji, obrascu i referenci. Primjer iz demo sustava: „A form table contains no cells” na obrascu MOD\_PU\_OMO.
2. **Objava u interno okruženje.**
3. **Objava u sandbox.**
4. **Objava u produkciju.**

Tijekom objave sustav redom:

1. učitava konfiguraciju;
2. provjerava strukturu i pravila;
3. generira XSD;
4. po izboru generira Excel predloške i konfiguracije prikaza;
5. ažurira sustave *Analytics* i *ICE*.

| Generirana datoteka | Namjena |
| --- | --- |
| MOD\_T\_v3.0.xsd | Shema prema kojoj se provjerava XML koji banka preda |
| MOD\_T\_v3.0.json | Konfiguracija obrade izvješća |
| MOD\_T\_v3.0\_input\_template.xlsx | Excel predložak za unos |
| MOD\_T\_v3.0\_specification.xlsx | Specifikacija izvješća |
| MOD\_T\_v3.0\_viewer.json | Konfiguracija prikaza predanih podataka |

Zaslon **Test report** omogućuje unos probnih podataka po obrascima, uvoz i izvoz XML-a, izvoz u Excel i pokretanje provjere jednadžbi prije objave.

## Ključni nalazi

1. **Srž sustava je lanac obrasci kao podaci → XSD → provjera predanih izvješća.** Sve ostalo podržava taj lanac.
2. **Obrasci se verzioniraju odvojeno od izvješća.** Verzija izvješća pokazuje na određene verzije obrazaca, što dovodi do neusklađenosti („older form versions”).
3. **Obrazac može mijenjati samo jedna osoba u isto vrijeme** (zaključavanje *Check in*), čak i kad bi dvije osobe radile na različitim tablicama.
4. **Greške u dizajnu otkrivaju se kasno**, tek u koraku provjere prije objave. Verzija MOD\_T 3.0 u demo sustavu zaustavljena je upravo tamo.
5. **Mapiranje u skladište radi se ručno, ćeliju po ćeliju.** U demo sustavu za MOD\_T su mapirana 3 od 9 obrazaca.
6. **Šifre izvješća nisu jedinstvene.** Dva različita izvješća (1019 i 1028) imaju šifru MOD\_T.
7. **Svaki korak objave ponovno generira izlazne datoteke.** Zato je teže dokazati da je u produkciji točno ono što je testirano.

## Pretpostavke

- Pregled je bio **samo za čitanje**: ništa nije zaključano, provjereno ni objavljeno. Ponašanje iza tih gumba zaključeno je iz natpisa i statusa.
- Banke predaju izvješća u **XML** formatu kroz portal EWP, koji je izvan RTM-a.
- Stvarne predaje provjeravaju se prema verzijama sa statusom *Objavljeno*.
- Plava i žuta boja ćelija u dizajneru označavaju izračunata i uvjetna polja.

## Otvorena pitanja

- [ ] Kakva je **sintaksa formula** za izračunata polja, uvjetna polja i pravila provjere? U demo sustavu nije bilo primjera.
- [ ] Tko koristi **interno okruženje, sandbox i produkciju**? Može li se objavljena verzija povući?
- [ ] Što znači **tip procesa „SI”** i koji su svi tipovi razdoblja i tipovi ćelija?
- [ ] Što je **„Aspect”** u dijalogu mapiranja ćelije?
- [ ] Što su sustavi **Analytics** i **ICE** i što primaju pri objavi?
- [ ] Je li dvostruka šifra **MOD\_T** namjerna ili greška u podacima?
