# Sklad pro malý e-shop (Dřevěnka s.r.o.)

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
   *Rozhodnutí:* Položky jedné objednávky se primárně alokují z centrálního skladu v Hradci Králové. Pokud tam zásoba nestačí a je k dispozici v Třebechovicích, systém umožní rozdělit výdej položek mezi sklady v rámci jedné zákaznické objednávky. Zákazník dostává jednu objednávku a jeden daňový doklad.

2. **Co znamená „dost zásob“ a okamžik odečtení**  
   *Rozhodnutí:* Systém striktně odděluje fyzický stav a rezervované množství:  
   $$\text{Dostupná zásoba} = \text{Fyzická zásoba na skladě} - \text{Rezervováno pro otevřené objednávky}$$  
   Zboží se **rezervuje okamžitě při vytvoření objednávky** (tím se zamezí přeprodání jinému zákazníkovi). **Fyzický odpis ze skladu** proběhne až ve chvíli fyzického zabalení a expedice (`EXPEDOVÁNO`), kdy se současně zapíše transakční výdejový pohyb do deníku pohybů.

3. **Záporný stav a inventura**  
   *Rozhodnutí:* Záporný stav zásob je v systému striktně zakázán na úrovni databázového omezení (`CHECK (quantity >= 0)`). Pokud v garáži realita nesedí s evidencí, systém neumožní jít do mínusu, ale poskytuje funkci **Inventurní vyrovnání**. Ta vygeneruje speciální auditovaný pohyb (`INVENTURA_MANKO` nebo `INVENTURA_PREBYTEK`) s povinným komentářem obsluhy a nastaví fyzický stav na skutečně napočítanou hodnotu.

4. **Varianty produktu**  
   *Rozhodnutí:* Každá varianta (např. barevné provedení téže dřevěné káči) je v databázi evidována jako **samostatný produkt s vlastním unikátním kódem (SKU)** a vlastní skladovou zásobou. Produkty mohou sdílet stejný název modelu a stejné kategorie. Tento přístup zachovává naprostou čistotu skladové evidence.

5. **Změna objednávky po zaplacení**  
   *Rozhodnutí:* Úprava objednávky je povolena **pouze do okamžiku expedice** (stavy `PŘIJATA` nebo `ZPRACOVÁVÁ_SE`). Při odebrání či přidání položky systém uvolní nebo vytvoří příslušné rezervace. Jakmile je objednávka přepnuta do stavu `EXPEDOVÁNO`, je uzamčena proti dalším změnám a případná změna se řeší standardní vratkou/reklamací nebo novou objednávkou.

---

## 3. Návrh architektury aplikace

Aplikace striktně dodržuje **třívrstvou architekturu se závislostmi jedním směrem** podle požadavků PPRO.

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

Model obsahuje **8 entit** (minimum je 5) a **2 vazby M:N** (minimum je 1):

1. **`Product` (Produkt/varianta):** Id, SKU kód, název, popis, nákupní cena, prodejní cena, minimální požadovaná zásoba.
2. **`Category` (Kategorie):** Id, název, popis.
3. **`ProductCategory` (Vazební tabulka M:N):** Spojuje produkt s více kategoriemi.
4. **`Warehouse` (Sklad):** Id, název (Hradec Králové, Třebechovice), lokace/popis, jeAktivni.
5. **`StockItem` (Skladová zásoba):** Id, ProductId, WarehouseId, FyzickéMnožství, RezervovanéMnožství (s integritním omezením `Fyzické >= Rezervované` a `Fyzické >= 0`).
6. **`Customer` (Zákazník):** Id, jméno, příjmení, e-mail, telefon, adresa (nemaže se).
7. **`Order` (Objednávka):** Id, CustomerId, DatumVytvoření, StavObjednávky (`PŘIJATA`, `REZERVACE_POTVRZENA`, `EXPEDOVÁNA`, `STORNOVÁNA`), CelkováČástka.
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

- [x] **Tři vrstvy se závislostmi jedním směrem:** Web/API $\to$ Core/App $\to$ Data/Infrastructure.
- [x] **Relační databáze v Dockeru s verzovanými migracemi:** PostgreSQL + automatické aplikování migrací při startu.
- [x] **Minimálně 5 entit a alespoň jedna vazba M:N:** 9 entit, 2 vazby M:N (`ProductCategory`, `OrderItem`).
- [x] **Automatizované testy:**
  - Jednotkové testy: validace výpočtu dostupné zásoby, zamezení rezervace při nedostatku, fixace cen položek.
  - Integrační test: vytvoření objednávky, rezervace a úspěšné provedení fyzické expedice se zápisem do `StockMovement` proti běžící testovací databázi.
- [x] **docker compose up a aplikace běží:** Jediný příkaz nastartuje databázi i aplikační server bez nutnosti ručních zásahů.
- [x] **Průběžná historie na GitHubu:** Verzování od začátku semestru.
- [x] **Syntetická data:** Žádné reálné osobní údaje, pouze generovaná data dřevěných hraček a fiktivních zákazníků.
- [x] **Žádná hesla v repozitáři:** Všechny konfigurační klíče a hesla k DB načítána z proměnných prostředí.

---

## 6. Spuštění aplikace krok za krokem

### Prerekvizity
* Docker & Docker Compose

### Spuštění
```bash
docker compose up --build
```
Aplikace automaticky:
1. Nastartuje PostgreSQL databázi na portu `5432`.
2. Provede veškeré migrace schématu.
3. Naplní databázi výchozími syntetickými daty (sklady Hradec a Třebechovice, kategorie, produkty, demo zákazníci).
4. Zpřístupní webové API na adrese `http://localhost:5000` (Swagger UI na `http://localhost:5000/swagger`).

---

## 7. Deník změn a reakcí na konzultace („Klient na cvičení“)

*Tato sekce slouží pro záznam požadavků a úprav zadaných vyučujícím během semestrálních cvičení.*

| Datum cvičení | Požadavek klienta / změna | Dopad na model a kód | Stav realizace |
| :--- | :--- | :--- | :--- |
| *23. 10. 2026* | Výchozí schválení zadání B a otevřených bodů | Vytvořen základní datový model a architektura | Dokončeno |
