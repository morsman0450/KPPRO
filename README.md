# Sklad pro malý e-shop (Dřevěnka s.r.o.)

Česká webová aplikace eviduje katalog, zásoby ve dvou skladech, zákazníky a objednávky. Na přehledu ukazuje produkty k doplnění a poslední skladové pohyby.

Technická dokumentace: [PDF k odevzdání](docs/PPRO-Drevenka-dokumentace.pdf) · [Editovatelný Word](docs/PPRO-Drevenka-dokumentace.docx).

Semestrální projekt pro předmět **Pokročilé programování (PPRO)**, FIM UHK  
Akademický rok: **ZS 2026/2027**  
Zvolené zadání: **Zadání B – Sklad pro malý e-shop**  
Klient: **Petr Doležal, Dřevěnka s.r.o.**  
Konzultant / vyučující: **dominik.palla@uhk.cz**  

---

## 1. Zadání klienta a analýza domény

### 1.1 Výchozí situace klienta („Jak to mají dnes“)
Pan Petr Doležal podniká 10 let v prodeji dřevěných hraček (cca 400 položek). Poslední tři roky mu rostou tržby a stávající evidence v Excelu přestala stačit.
* **Problém se souborem:** Jeden sdílený soubor v Excelu má otevřený více lidí na třech počítačích současně.
* **Dva sklady:** 
  1. *Centrální sklad v Hradci Králové* (hlavní expedice).
  2. *Sklad Třebechovice pod Orebem* (garáž pro sezónní a nadnormativní zásoby).
* **Objednávky a přeprodej:** Objednávky z e-shopu chodí e-mailem a přepisují se ručně. Dvakrát měsíčně se stane, že e-shop prodá zboží, které fyzicky není skladem, a klient musí volat zákazníkům s omluvou.
* **Neevidované přesuny:** Zboží se mezi Hradcem a Třebechovicemi převáží bez jakéhokoliv zápisu, takže není dohledatelné, kde se zboží nachází.

---

### 1.2 Co klient chce (Funkční požadavky)
1. **Produkty a kategorie:** Produkt má název, kód (SKU), popis, nákupní a prodejní cenu. Produkt může patřit do více kategorií současně (např. tatáž káča je „pro batolata“ i „dárky do 500 Kč“ $\to$ vazba M:N).
2. **Zásoby po skladech:** U každého produktu přehledně evidovat, kolik kusů leží v Hradci a kolik v Třebechovicích.
3. **Objednávky zákazníků:** Evidence zákazníka, data objednávky, stavu a jednotlivých položek (množství + zafixovaná prodejní cena v okamžiku nákupu).
4. **Odmítnutí objednávky při nedostatku zásob:** Klíčová funkce zabraňující přeprodání zboží.
5. **Dohledatelnost pohybů:** Ke každému výdeji i příjmu evidovat zdrojový a cílový sklad a důvod pohybu.
6. **Přesun mezi sklady:** Možnost zadat a zaevidovat interní převod zboží mezi Hradcem a Třebechovicemi.
7. **Minimální zásoba a doporučení doobjednání:** Dashboard s produkty pod nastavenou minimální zásobou.
8. **Měsíční obrat po kategoriích:** Report tržeb za zvolený měsíc rozpadlý podle kategorií zboží.

---

### 1.3 Na čem klient trvá (Obchodní pravidla – vynucená aplikací)
* **Vydat víc, než je na skladě, nesmí jít:** Fyzická zásoba nesmí klesnout pod nulu (`CHECK quantity >= 0`).
* **Neměnnost ceny v objednávce:** Změna ceníku produktu se nesmí promítnout do již přijatých a odeslaných objednávek.
* **Auditovatelnost každé změny zásob:** Každý pohyb (příjem, výdej, převod, korekce) musí mít neměnný záznam v deníku pohybů.
* **Zákazník se nemaže:** Zákaznická data zůstávají v systému kvůli historii a budoucím reklamacím.

---

### 1.4 Co klient prohodí mimochodem (Nálady a budoucí přání)
* *„Poštovné řešit nemusíme, to počítá e-shop.“* $\to$ Poštovné se neeviduje jako skladová položka.
* *„Ať to jde používat i z mobilu, já jsem půlku dne ve skladu.“* $\to$ Responzivní, čisté webové rozhraní.
* *„Faktury zatím ne, ale jednou určitě.“* $\to$ Architektura počítá s budoucí fakturační vazbou.
* *„Nejradši bych to měl barevně, ať vidím, co hoří.“* $\to$ Vizuální zvýraznění kritického stavu zásob (červená barva pod minimem).

---

## 2. Rozhodnutí (Řešení otevřených bodů klienta)

Následující rozhodnutí závazně řeší nejasnosti klienta a slouží jako podklad pro obhajobu:

1. **Objednávka ze dvou skladů naráz**  
   *Rozhodnutí:* Položky jedné objednávky se primárně alokují z centrálního skladu v Hradci Králové. Pokud tam zásoba nestačí a je k dispozici v Třebechovicích, systém umožní rozdělit výdej položek mezi sklady v rámci jedné zákaznické objednávky. Navenek zůstává jedna objednávka. Každá její skladová položka nese vlastní sklad výdeje.

2. **Co znamená „dost zásob“ a okamžik odečtení**  
   *Rozhodnutí:* Systém striktně odděluje fyzický stav a rezervované množství:  
   $$\text{Dostupná zásoba} = \text{Fyzická zásoba na skladě} - \text{Rezervováno pro otevřené objednávky}$$  
   Zboží se **rezervuje okamžitě při vytvoření objednávky** (tím se zamezí přeprodání jinému zákazníkovi). **Fyzický odpis ze skladu** proběhne až ve chvíli fyzického zabalení a expedice (`EXPEDOVÁNO`), kdy se současně zapíše transakční výdejový pohyb do deníku pohybů.

3. **Záporný stav a inventura**  
   *Rozhodnutí:* Záporný stav zásob je v systému striktně zakázán na úrovni databázového omezení (`CHECK (quantity >= 0)`). Pokud v garáži realita nesedí s evidencí, systém neumožní jít do mínusu, ale poskytuje funkci **Inventurní vyrovnání**. Ta vygeneruje speciální auditovaný pohyb (`INVENTURA_MANKO` nebo `INVENTURA_PREBYTEK`) s povinným komentářem obsluhy a nastaví fyzický stav na skutečně napočítanou hodnotu. Pokud je počet nižší než počet rezervovaných kusů, je třeba nejdřív upravit nebo stornovat otevřené objednávky.

4. **Varianty produktu**  
   *Rozhodnutí:* Každá varianta (např. barevné provedení téže dřevěné káči) je v databázi evidována jako **samostatný produkt s vlastním unikátním kódem (SKU)** a vlastní skladovou zásobou. Produkty mohou sdílet stejný název modelu a stejné kategorie. Tento přístup zachovává naprostou čistotu skladové evidence.

5. **Změna objednávky po zaplacení**  
   *Rozhodnutí:* Úprava objednávky je povolena **pouze do okamžiku expedice** (stavy `Pending` nebo `Confirmed`). Při odebrání či přidání položky systém uvolní nebo vytvoří příslušné rezervace. U existujícího produktu se při změně množství zachová původní cena. Nově přidaný produkt přebírá aktuální ceníkovou cenu. Jakmile je objednávka přepnuta do stavu `EXPEDOVÁNO`, je uzamčena proti dalším změnám a případná změna se řeší standardní vratkou/reklamací nebo novou objednávkou.

6. **Minimum a měsíční obrat**
   Minimum se porovnává se součtem fyzických kusů v obou skladech. Doporučené množství pokryje rozdíl do minima. Obrat vychází z data expedice v časovém pásmu `Europe/Prague` a z uložené jednotkové ceny. Produkt patří do všech svých aktuálních kategorií. Souhrn obratu počítá každou prodanou položku jednou, včetně položek bez kategorie.

---

## 3. Návrh architektury aplikace

Aplikace má tři vrstvy. Prezentační vrstva volá aplikační služby. Ty pracují s rozhraními repozitářů v projektu Core. Infrastructure tato rozhraní implementuje, takže Core neodkazuje na EF Core ani PostgreSQL. `Program.cs` je místo, kde se všechny závislosti propojí.

```
┌────────────────────────────────────────────────────────┐
│             Prezentační vrstva (Web / API)             │
│  - REST API Kontrolery / Endpointy                     │
│  - Validace vstupních DTO požadavků                    │
│  - Mapování odpovědí a HTTP status kódy                │
└───────────────────────────┬────────────────────────────┘
                            │ (závislost pouze dolů)
                            ▼
┌────────────────────────────────────────────────────────┐
│           Aplikační a doménová vrstva (Core)           │
│  - Doménové entity a hodnotové objekty                 │
│  - Obchodní pravidla (výpočet dostupnosti, rezervace)   │
│  - Servisní služby (OrderService, StockMovementService)│
│  - Rozhraní pro perzistenci (IRepository rozhraní)     │
└───────────────────────────┬────────────────────────────┘
                            │ (inverze závislostí)
                            ▼
┌────────────────────────────────────────────────────────┐
│        Infrastrukturní a datová vrstva (Data)          │
│  - Implementace repozitářů                             │
│  - Databázový kontext (ORM / EF Core / Migrace)        │
│  - Relační databáze PostgreSQL v Docker kontejneru     │
│  - Verzované migrace a počáteční seed syntetických dat │
└────────────────────────────────────────────────────────┘
```

* **Záruka jednosměrnosti:** Prezentační vrstva nezná databázové mechanismy. Aplikační logika je nezávislá na způsobu uložení. Žádný endpoint nevolá přímé SQL dotazy.

---

## 4. Datový model (Entity a vazby)

Model obsahuje **9 entit** (minimum je 5) a **2 vazby M:N** (minimum je 1):

1. **`Product` (Produkt/varianta):** Id, SKU kód, název, popis, nákupní cena, prodejní cena, minimální požadovaná zásoba.
2. **`Category` (Kategorie):** Id, název, popis.
3. **`ProductCategory` (Vazební tabulka M:N):** Spojuje produkt s více kategoriemi.
4. **`Warehouse` (Sklad):** Id, název (Hradec Králové, Třebechovice), lokace/popis, jeAktivni.
5. **`StockItem` (Skladová zásoba):** Id, ProductId, WarehouseId, FyzickéMnožství, RezervovanéMnožství (s integritním omezením `Fyzické >= Rezervované` a `Fyzické >= 0`).
6. **`Customer` (Zákazník):** Id, jméno, příjmení, e-mail, telefon, adresa (nemaže se).
7. **`Order` (Objednávka):** Id, CustomerId, DatumVytvoření, StavObjednávky (`Pending`, `Confirmed`, `Dispatched`, `Cancelled`), CelkováČástka.
8. **`OrderItem` (Položka objednávky – M:N mezi Order a Product):** Id, OrderId, ProductId, WarehouseId (odkud se expeduje), Množství, JednotkováCena (zafixovaná historická cena v okamžiku prodeje).
9. **`StockMovement` (Deník skladových pohybů / Audit ledger):** Id, ProductId, ZdrojovýSkladId (nullable pro nákup), CílovýSkladId (nullable pro prodej), TypPohybu (`PŘÍJEM_NÁKUP`, `VÝDEJ_OBJEDNÁVKA`, `PŘESUN_MEZI_SKLADY`, `INVENTURA_MANKO`, `INVENTURA_PŘEBYTEK`), Množství, DatumAČas, ReferenčníObjednávkaId (nullable), Poznámka.

### 4.1 ER Diagram (Mermaid)

```mermaid
erDiagram
    PRODUCT ||--o{ PRODUCT_CATEGORY : has
    CATEGORY ||--o{ PRODUCT_CATEGORY : belongs_to
    PRODUCT ||--o{ STOCK_ITEM : holds
    WAREHOUSE ||--o{ STOCK_ITEM : stores
    CUSTOMER ||--o{ ORDER : places
    ORDER ||--|{ ORDER_ITEM : contains
    PRODUCT ||--o{ ORDER_ITEM : ordered_as
    WAREHOUSE ||--o{ ORDER_ITEM : dispatched_from
    PRODUCT ||--o{ STOCK_MOVEMENT : tracks
    WAREHOUSE ||--o{ STOCK_MOVEMENT : moves_source
    WAREHOUSE ||--o{ STOCK_MOVEMENT : moves_target

    PRODUCT {
        int id PK
        string sku UK
        string name
        decimal purchase_price
        decimal selling_price
        int min_stock_level
    }

    CATEGORY {
        int id PK
        string name
        string description
    }

    PRODUCT_CATEGORY {
        int product_id PK, FK
        int category_id PK, FK
    }

    WAREHOUSE {
        int id PK
        string name
        string address
    }

    STOCK_ITEM {
        int id PK
        int product_id FK
        int warehouse_id FK
        int physical_quantity
        int reserved_quantity
    }

    CUSTOMER {
        int id PK
        string name
        string email
        string phone
        string address
    }

    ORDER {
        int id PK
        int customer_id FK
        datetime created_at
        string status
        decimal total_price
    }

    ORDER_ITEM {
        int id PK
        int order_id FK
        int product_id FK
        int warehouse_id FK
        int quantity
        decimal unit_price
    }

    STOCK_MOVEMENT {
        int id PK
        int product_id FK
        int source_warehouse_id FK
        int target_warehouse_id FK
        string movement_type
        int quantity
        datetime timestamp
        int order_id FK
        string note
    }
```

---

## 5. Kontrolní seznam povinného minima PPRO

- Tři vrstvy. ASP.NET Core API a statický web, aplikační logika v Core, EF Core s PostgreSQL v Infrastructure.
- Devět entit, vazby M:N přes `ProductCategory` a `OrderItem`, verzované migrace a databáze v Dockeru.
- Automatické testy pravidel i samostatný integrační test proti PostgreSQL.
- Sestavení a spuštění přes Docker Compose.
- Technická dokumentace ve Wordu a v PDF v adresáři `docs/`.
- Skutečné konzultace a průběh semestru zaznamenává autor projektu. GitHub zobrazuje skutečné commity a datum jejich provedení.

## 6. Spuštění aplikace krok za krokem

Vyžaduje Docker s příkazem `docker compose` a volný port 5000. V terminálu přejděte do kořene repozitáře a spusťte:

```bash
docker compose up --build
```

Compose spustí PostgreSQL a po kontrole dostupnosti databáze spustí API. Aplikace aplikuje migrace a do prázdné databáze vloží syntetické produkty, oba sklady, zákazníky a ukázkovou expedici.

- Aplikace: <http://localhost:5000>
- Swagger: <http://localhost:5000/swagger>
- Školní demo používá syntetická data a lokální web bez přihlášení. PostgreSQL je ve výchozím nastavení dostupný jen uvnitř sítě Compose. Hostitelský port webu lze upravit proměnnou `DREVENKA_PORT`.
- Máte-li databázový svazek ze starší verze s heslem, nastavte `DREVENKA_DB_PASSWORD` na stávající hodnotu v lokálním ignorovaném `.env`. Pro novou databázi s heslem lze zároveň nastavit `DREVENKA_DB_AUTH_METHOD=scram-sha-256`.
- `docker compose down` zastaví služby a ponechá databázová data ve svazku.

### První průchod aplikací

1. V **Přehledu** uvidíte například vláčkodráhu a hasičské auto pod minimem.
2. V **Zásobách a produktech** vyhledejte červenou káču. Porovnejte fyzické, rezervované a dostupné kusy v obou skladech. Zkuste upravit cenu nebo kategorii.
3. V **Objednávkách** napište do pole **Zákazník** například `novak` a vyberte Jana Nováka. Zákazníky lze najít podle části jména nebo e-mailu. Do pole **Produkt** napište `káča` nebo `kaca` a vyberte červenou variantu. Hledání produktů pracuje s částí názvu, SKU a více slovy. Rezervujte více kusů, než se nachází v hlavním skladu, avšak méně než součet obou skladů. V detailu se zobrazí dva řádky se sklady. Zkuste také množství nad součtem volných zásob.
4. Změňte ceníkovou cenu produktu a otevřete původní objednávku. Cena položky zůstane fixovaná. Po expedici se sníží fyzický stav a v **Skladových pohybech** přibude výdej z každého použitého skladu.
5. Ve **Skladových pohybech** zapište příjem, přesun a inventurní rozdíl. Vyzkoušejte filtr podle skladu a produktu.
6. V **Měsíčním obratu** vyberte měsíc expedice a porovnejte souhrn a částky po kategoriích.

## 7. Automatizované testy

Pro lokální testy je potřeba SDK .NET 10. Standardní příkaz spustí osm testů doménové a aplikační logiky včetně scénáře s EF Core InMemory. PostgreSQL scénář se zapne připojením k testovacímu serveru. Test si založí samostatnou databázi s náhodným názvem, aplikuje migrace a po dokončení ji odstraní.

```bash
dotnet test Drevenka.slnx
docker run -d --rm --name drevenka-test-db -e POSTGRES_HOST_AUTH_METHOD=trust -p 127.0.0.1:55432:5432 postgres:16-alpine
docker exec drevenka-test-db pg_isready -U postgres
DREVENKA_TEST_DB='Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres' dotnet test Drevenka.slnx
docker stop drevenka-test-db
```

Počkejte, až `pg_isready` vrátí `accepting connections`. V PowerShellu nastavte proměnnou příkazem `$env:DREVENKA_TEST_DB = 'Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres'` a spusťte `dotnet test Drevenka.slnx` samostatně.

Scénář proti PostgreSQL ověřuje rezervaci z obou skladů, odmítnutí přeprodeje, změnu položek, fixovanou cenu, expedici, obrat, odmítnutí zastaralého souběžného zápisu a databázová omezení skladových zásob a deníku. Ověření proti PostgreSQL 16 dne 18. 12. 2026 dokončilo 9 testů úspěšně. V prohlížeči Chromium prošel postup od vytvoření produktu po expedici a obrat, včetně ověření navigace při šířce 390 pixelů. Docker Compose v cloudu spustil PostgreSQL i API z předem sestaveného balíčku. Čisté sestavení Docker obrazu bylo v cloudu přerušeno kvůli docházejícímu místu na disku.

## 8. Deník změn a reakcí na konzultace

| Datum | Změna | Dopad na projekt |
| :--- | :--- | :--- |
| 23. 10. 2026 | Základ zadání B | Výchozí datový model, API, migrace a základní testy. |
| 18. 12. 2026 | Doplnění požadavků zadání B | Obsluha v českém webu, správa katalogu a zákazníků, dělená rezervace, editace objednávek, příjem, obrat a ověření proti PostgreSQL. |
| 18. 12. 2026 | Z9 – Při výběru produktu v objednávce najít „Dřevěnou káču“ zadáním „káča“. | Pole **Produkt** průběžně filtruje podle části názvu nebo SKU i bez diakritiky. |
| 18. 12. 2026 | Z10 – Nabídnout stejné vyhledávání při výběru zákazníka. | Pole **Zákazník** průběžně filtruje podle části jména nebo e-mailu i bez diakritiky. |

## 9. Protokol o zacyklení a práce s AI

Pokus spustit dvě instance Docker obrazu SDK pro obnovu balíčků a nástroj migrací selhal chybou `no space left on device`. Zaplněný disk poté znemožnil start shellu v sandboxu. Místo opakování stejného pokusu byl odstraněn nově stažený obraz SDK. Sestavení a testy následně proběhly pomocí SDK rozbaleného do pracovního adresáře. PostgreSQL zůstal v kontejneru. Podrobný protokol je v technické dokumentaci.

OpenAI Codex pomáhal s porovnáním kódu se zadáním, doplněním API, webu, migrace, testu PostgreSQL a vyplněním Word šablony. Ověření zahrnuje automatické testy a kontrolu obslužných scénářů. Přehled práce s AI je také součástí dokumentace.
