# Sklad pro malý e-shop (Dřevěnka s.r.o.)

Semestrální projekt pro předmět **Pokročilé programování (PPRO)**, FIM UHK  
Akademický rok: ZS 2026/2027  
Zadání: **B – Sklad pro malý e-shop**  
Klient: Petr Doležal, Dřevěnka s.r.o.  

---

## 1. Popis domény a zadání klienta

Klient provozuje e-shop s dřevěnými hračkami (cca 400 položek) a spravuje zásoby ve dvou fyzických skladech:
1. **Centrální sklad Hradec Králové** (hlavní sklad pro rychlou expedici)
2. **Sklad Třebechovice** (bývalá garáž pro sezónní a nadnormativní zásoby)

Cílem systému je nahradit stávající evidenci v Excelu, zamezit přeprodávání nedostupného zboží, přesně evidovat veškeré pohyby a převody mezi sklady a poskytnout přehledy o minimálních zásobách a měsíčních obratech.

---

## 2. Rozhodnutí (řešení otevřených bodů klienta)

Následující rozhodnutí řeší nejasnosti a otevřené body ze zadání klienta:

1. **Objednávka ze dvou skladů naráz**  
   *Rozhodnutí:* Položky jedné zákaznické objednávky se primárně alokují z centrálního skladu v Hradci Králové. Pokud tam zásoba nestačí a je k dispozici v Třebechovicích, systém vytvoří interní požadavek na závoz/převod, případně umožní rozdělenou expedici položek. Zákazník má vždy jednu objednávku i fakturu.

2. **Dostupnost zásob a okamžik odečtení**  
   *Rozhodnutí:* Systém striktně odděluje fyzický stav a rezervace:  
   $$\text{Dostupná zásoba} = \text{Fyzická zásoba} - \text{Rezervováno}$$  
   Zásoba se rezervuje v okamžiku přijetí/vytvoření objednávky (což okamžitě zabrání jejímu prodeji jinému zákazníkovi). Fyzický odpis ze skladu proběhne až při fyzické expedici se zápisem do deníku pohybů.

3. **Záporný stav zásob a inventury**  
   *Rozhodnutí:* Záporný stav zásob je v databázi striktně zakázán integritním omezením (`CHECK (quantity >= 0)`). Zjištěné rozdíly mezi fyzickou realitou a evidencí se řeší modulem inventury, který vygeneruje korekční skladový pohyb (`INVENTURA_MANKO` nebo `INVENTURA_PREBYTEK`) s povinným zdůvodněním a stoprocentní auditní stopou.

4. **Varianty produktů**  
   *Rozhodnutí:* Každá varianta (např. barevné provedení téže káči) je vedena jako plnohodnotný produkt s vlastním unikátním kódem (SKU) a vlastní skladovou evidencí. Produkty mohou sdílet společnou skupinu/nadřazený produkt a více kategorií.

5. **Změna objednávky po zaplacení**  
   *Rozhodnutí:* Objednávku lze upravovat pouze do okamžiku zahájení balení / expedice (stav `PŘIJATA` / `ČEKÁ_NA_EXPEDICI`). Při změně položek dojde k přepočtu rezervací. Po přechodu do stavu `EXPEDOVÁNO` je objednávka uzamčena a případné změny se řeší novou objednávkou nebo vratkou.

---

## 3. Architektura a povinné minimum

Aplikace splňuje povinné minimum předmětu PPRO:
- **Třívrstvá architektura** se závislostmi jedním směrem:
  - *Prezentační vrstva:* REST API / Webové rozhraní
  - *Aplikační / doménová vrstva:* Obchodní pravidla, správa rezervací a pohybů
  - *Datová vrstva:* ORM, migrace schématu, PostgreSQL
- **Relační databáze:** PostgreSQL běžící v kontejneru
- **Vazba M:N:** 
  - `Product` $\leftrightarrow$ `Category` (produkt patří do více kategorií)
  - `Order` $\leftrightarrow$ `Product` (položky objednávky s historicky fixovanou cenou)
- **Spuštění:** Plně kontejnerizováno přes `docker compose up`
