# Nova RTM aplikacija – dizajn

Dec 19, 2026 · @Matija Belancic

Nova aplikacija zadržava srž današnjeg RTM-a: obrasci se opisuju kao podaci, objavljuju se kao XSD, a predana izvješća provjeravaju se prema njemu. Gradi se kao jedan servis s jednom bazom podataka i jednim spremištem datoteka.

## Načela dizajna

Dizajn počiva na **tri ideje**. Sve ostalo je uobičajena web aplikacija.

1. **Jedan model tablice.** Fiksna i otvorena tablica su ista stvar: stupci plus retci koje zadaje dizajner ili ih dodaje banka. Jedan model znači jedan generator, jedan validator i jedan mehanizam pravila.
2. **Objavi jednom, nikad ne mijenjaj.** Objava zamrzava verziju predloška u paket koji sadrži XML definiciju, XSD, vrijednosti šifrarnika i digitalni otisak (SHA-256). Predaja se uvijek provjerava prema točno tom paketu, i nakon deset godina.
3. **Kopiraj, ne dijeli.** Nova verzija potpuno kopira prethodnu, uključujući obrasce. Ništa se ne dijeli između verzija, pa promjena verzije 4.0 ne može pokvariti 3.0.

**Što namjerno ostaje jednostavno:**

- **Jedan servis za isporuku.** API i pozadinski validator rade u istom procesu.
- **Jedna relacijska baza (PostgreSQL)**, koja služi i kao red čekanja poslova. Ne treba poseban message broker.
- **Jedno spremište datoteka** za XSD-ove i predane XML-ove. U MVP-u je to mapa na disku, kasnije cloud spremište.
- **Bez mikroservisa, event sourcinga i CQRS-a.** Opterećenje (desetci izvješća, stotine banaka) ih ne opravdava.

## Domenski model

*Diagram: Verzija predloška sadrži cijeli dizajn i zamrzava se pri objavi (domenski model · 11 entiteta)*

- **Gornji red, slijeva nadesno:** životni put predloška. Dizajnira se, zamrzava i zatim služi za provjeru predaja.
- **Srednji stupac, odozgo prema dolje:** kako je predložak građen.

| Entitet | Pripada | Ključni atributi | Važno pravilo |
| --- | --- | --- | --- |
| Izvješće | – | Šifra, naziv, učestalost | Šifra je jedinstvena (danas nije) |
| Verzija predloška | Izvješće | Major.Minor, vrijedi od/do, status | Mijenjati se može samo Nacrt |
| Obrazac | Verzija predloška | Šifra, naziv, obavezan | Kopira se s verzijom, nikad se ne dijeli |
| Polje | Obrazac | Šifra, naziv, tip, obaveznost | – |
| Tablica | Obrazac | Šifra, Fiksna ili Otvorena | Otvorena tablica mora imati ključni stupac |
| Redak / stupac | Tablica | Šifra (R0010 / C0010), naziv, tip, obaveznost, ključ | Fiksna tablica navodi retke, otvorena ne |
| Ćelija | Redak × stupac (izračunato) | Šifra, tip, obaveznost | Svaka ćelija mora imati tip |
| Šifrarnik | Zajednički rječnik | Vrijednosti s datumima važenja | Vrijednosti se povlače, nikad ne brišu |
| Pravilo provjere | Verzija predloška | Izraz, ozbiljnost, poruka | Provjerava se pri spremanju (kasnija faza) |
| Objavljeni paket | Verzija predloška | XSD, definicija, otisak | Nikad se ne mijenja |
| Predaja | Objavljeni paket | Izvorna datoteka, rezultat, greške | Nikad se ne mijenja |

### Fiksne i otvorene tablice

|  | Fiksna tablica | Otvorena tablica |
| --- | --- | --- |
| Stupci | Zadaje dizajner (C0010, C0020…) | Zadaje dizajner |
| Retci | Zadaje dizajner (R0010, R0020…) | **Dodaje banka**, jedan po stavci |
| Identifikacija retka | Šifra, npr. R0010 | **Ključni stupac**, npr. ISIN; mora biti jedinstven |
| Adresa ćelije | R0010C0020 | C0020, ponavlja se u svakom retku |
| Tipična veličina | Desetci do stotine ćelija | Tisuće redaka |

### Što se verzionira

- **Verzija predloška** sa svim obrascima, tablicama, ćelijama i pravilima verzionira se kao jedna cjelina: Nacrt → Objavljeno (zamrznuto) → Povučeno.
- **Šifrarnici** imaju vrijednosti s datumima važenja. Pri objavi se vrijednosti koje vrijede kopiraju u paket.
- **Objavljeni paket i predaja** se nikad ne mijenjaju.
- **Brojevi verzija** su *Major.Minor*. Major znači novo razdoblje ili promjenu strukture, a Minor ispravak (3.0 → 3.1). Za neko razdoblje vrijedi najviša objavljena verzija koja ga pokriva.

## Arhitektura

*Diagram: Jedan .NET servis, jedna baza, jedno spremište datoteka (arhitektura · 1 servis, 2 spremišta)*

Isporučuje se jedna aplikacija s tri dijela: API, generator i pozadinski validator. Oko rokova se skalira pokretanjem više kopija iste aplikacije.

**Objava predloška:**

1. Dizajner klikne *Objavi*.
2. API provjeri dizajn i generira XSD i definiciju.
3. Sprema ih u spremište s otiskom i označi verziju kao *Objavljeno*.
4. Ako bilo što ne uspije, ništa se ne objavljuje.

**Predaja izvješća:**

1. EWP učita XML banke.
2. API ga odmah zapiše u spremište i u nekoliko sekundi odgovori *zaprimljeno*.
3. Pozadinski validator uzima sljedeći posao iz PostgreSQL-a i provjerava datoteku prema zamrznutom XSD-u.
4. Rezultat i greške sprema s brojevima redaka.
5. EWP periodički dohvaća rezultat.

| Potreba | Izbor | Zašto |
| --- | --- | --- |
| Platforma | .NET 10 (dugoročna podrška) | Zadana platforma; podrška do 2028. |
| Baza | PostgreSQL | Relacijska i besplatna; služi i kao red čekanja, pa ne treba message broker |
| Velike datoteke | Spremište datoteka (mapa u MVP-u, kasnije cloud) | XML od desetak MB ne pripada u bazu |
| Prijava | Postojeći IFSS Keycloak | Već ga koristi EWP |
| Nadzor | OpenTelemetry | Radi s alatom koji tim za operacije već koristi |

## Kvaliteta i nadzor

Jedino što se nikako ne smije dogoditi jest da se rezultat provjere predanog izvješća tiho promijeni, npr. nakon nadogradnje biblioteke. Zato se trud oko kvalitete prvo usmjerava tamo.

### Kako osiguravamo kvalitetu

| Provjera | Što dokazuje | Kada |
| --- | --- | --- |
| Zlatne datoteke | Generirani XSD za referentno izvješće bajt po bajt odgovara odobrenoj kopiji; svaka promjena vidljiva je kao razlika na pregledu | Svaki build |
| Uzorci predaja | Skup ispravnih i neispravnih XML datoteka daje očekivani rezultat i greške (uključuje otvorenu tablicu s 50 000 redaka) | Svaki build |
| Jedinični testovi | Pravila tablica, verzioniranje, provjere | Svaki build |
| Isti izlaz dvaput | Dvostruko generiranje, i s različitim jezičnim postavkama, daje isti otisak | Svaki build |
| Integracijski testovi | API + stvarni PostgreSQL: dva dizajnera istovremeno, dva validatora ne obrađuju isti posao | Svaki pull request (sljedeći korak) |
| Ponovna provjera arhive | Uzorak starih predaja ponovno se provjerava; rezultat se ne smije promijeniti | Svake noći (kasnije) |
| CI zaštita | Ništa se ne spaja ako build i testovi ne prođu | Svaki pull request |

### Što bilježimo, mjerimo i na što alarmiramo

Bilježimo samo identifikatore i brojeve, nikad sadržaj predanih izvješća.

|  | Što |
| --- | --- |
| **Logovi** | Predložak objavljen ili odbijen; predaja zaprimljena i provjerena (rezultat, broj grešaka, trajanje); sukobi pri uređivanju; neočekivane greške s trace ID-om |
| **Metrike** | Broj predaja po satu, % neispravnih po izvješću, trajanje provjere, duljina reda čekanja, starost najstarijeg posla u redu |
| **Praćenje (tracing)** | Jedan trag od učitavanja datoteke do rezultata |
| **Zdravlje** | `/health/live` i `/health/ready` (baza, spremište, validator radi) |

| Alarm | Uvjet | Zašto |
| --- | --- | --- |
| Zaostatak | Najstariji posao čeka > 10 min | Banke čekaju, blizu je rok |
| Tehničke greške | > 1 % neuspjelih obrada u 15 min | Nešto je pokvareno, nije samo loš podatak |
| Greške API-ja | > 2 % odgovora 5xx u 5 min | Korisnici su pogođeni |
| Promjena otiska | Ponovno generirani XSD razlikuje se od spremljenog | Regulatorni rizik |

Alat: OpenTelemetry šalje sve u postojeći sustav nadzora (npr. Grafana).

## Realan opseg

|  | Stavka | Razlog |
| --- | --- | --- |
| **MVP sada** | Šifrarnici; izvješća; verzije (kopiranje, objava, povlačenje) | Potrebno za opis bilo kojeg izvješća |
| **MVP sada** | Obrasci, polja, fiksne i otvorene tablice | Srž sustava |
| **MVP sada** | Objava: XML definicija + XSD + otisak | Srž sustava |
| **MVP sada** | Predaja i provjera prema XSD-u, u pozadini | Datoteke od desetak MB ne mogu se provjeriti tijekom samog učitavanja |
| **MVP sada** | Zlatne datoteke, uzorci predaja; osnovni logovi, metrike, zdravlje | Štiti regulatorni ugovor |
| **Kasnije** | Jezik pravila (izračunata, uvjetna polja, provjere) | Vrijedno, ali XSD već hvata greške tipa, obaveznosti i dopuštenih vrijednosti. Čeka sintaksu današnjih formula |
| **Kasnije** | Korisničko sučelje dizajnera | API pokriva model; sučelje je zaseban posao |
| **Kasnije** | Zaštita od istovremenog uređivanja po tablici | Na početku vrijedi zadnje spremanje, uz upozorenje |
| **Kasnije** | Prijava i uloge (Keycloak) | Povezivanje s postojećom IFSS prijavom pri isporuci izvan testnog okruženja |
| **Kasnije** | Mapiranje u skladište | Nije potrebno za generiranje i provjeru |
| **Kasnije** | Interno / sandbox / produkcija | Isti paket se prenosi između okruženja prema otisku |
| **Nikada** | Mikroservisi, message broker, event sourcing | Opterećenje ih ne opravdava |
| **Nikada** | Zasebno verzioniranje obrazaca | Uklonjeno dizajnom (kopiraj, ne dijeli) |

## Ključni nalazi

1. **Jedan model pokriva obje vrste tablica.** Fiksna i otvorena tablica razlikuju se samo po tome tko zadaje retke, pa generator i validator imaju po jedan put kroz kod.
2. **Nepromjenjivost čini zahtjev za dugogodišnjom valjanošću jeftinim.** Objavljeni paket i predana datoteka se nikad ne mijenjaju, pa ponovna provjera stare predaje ne traži rekonstrukciju povijesti.
3. **Kopiranje cijele verzije jeftinije je od dijeljenja obrazaca.** Predložak ima najviše nekoliko MB, a kopiranje uklanja današnji problem „starijih verzija obrazaca”.
4. **Jedan servis s PostgreSQL-om dovoljan je za očekivano opterećenje.** Jedini težak posao je provjera, koja radi u pozadini i čita datoteku postupno, pa memorija ostaje mala i za datoteke od desetak MB.
5. **Prototip dokazuje cijeli lanac:** dizajn → objava XSD-a → predaja → rezultat, s testovima. Dio funkcionalnosti u njemu ide ispred MVP-a i može se isključiti.

## Pretpostavke

- Desetci izvješća, svako s nekoliko verzija godišnje; desetci obrazaca i tisuće podatkovnih točaka po izvješću.
- 20–50 dizajnera; istovremeno uređivanje iste tablice je rijetko, pa je na početku prihvatljivo „vrijedi zadnje spremanje” uz upozorenje.
- Stotine obveznika izvještavanja; datoteke do otprilike 200 MB; vrhunci opterećenja oko rokova.
- Rezultat provjere unutar 15 minuta od učitavanja je prihvatljiv.
- Tim već koristi .NET, PostgreSQL i alat za nadzor koji podržava OpenTelemetry.
- Predaje i dalje dolaze kroz EWP, koji poziva API nove aplikacije.

## Otvorena pitanja

- [ ] Uključiti jezik pravila u prvo izdanje ili početi samo s XSD provjerom?
- [ ] Koliko godina se moraju čuvati paketi i predaje? Mora li spremište biti nepromjenjivo (write-once)?
- [ ] Trebaju li interno okruženje, sandbox i produkcija od prvog dana?
- [ ] Koja je najveća veličina predaje i najveći broj predaja po satu oko roka?
- [ ] Je li prihvatljivo da verzije 3.1 i 3.0 pokrivaju isto razdoblje (za nove predaje vrijedi 3.1)?
- [ ] Koji sustavi (Analytics, ICE, skladište) trebaju objavljene pakete ili prihvaćene podatke, i u kojem obliku?
- [ ] Treba li prenijeti postojeće predloške iz RTM-a ili se nove verzije dizajniraju od početka?
