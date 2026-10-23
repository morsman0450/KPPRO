# AGENTS.md – Pravidla spolupráce a chování agenta

Tento dokument stanovuje závazná pravidla chování asistenta (Google Antigravity) při spolupráci na semestrálním projektu předmětu **Pokročilé programování (PPRO)** na FIM UHK.

---

## 1. Pravidlo schvalování akcí (Human-in-the-Loop)

1. **Zákaz samostatných úprav souborů:**
   - Agent **NIKDY** bez předchozího výslovného souhlasu uživatele nevytváří, needituje ani nemaže žádné soubory v repozitáři.
   - Před provedením změn agent vždy nejprve představí srozumitelný návrh řešení a **vyčká na pokyn uživatele**. Pokud pokyn nedostal, explicitně se zeptá na potvrzení.

2. **Zákaz samostatných Git operací:**
   - Agent **NIKDY** sám od sebe nespouští `git commit`, `git push`, přepínání větví ani manipulaci s historií.
   - Každý commit musí být předem odsouhlasen uživatelem včetně znění commit message.

3. **Zákaz spouštění destruktivních příkazů:**
   - Agent nespouští příkazy, které by mohly smazat neuloženou práci nebo poškodit lokální prostředí, bez výslovného potvrzení.

---

## 2. Jeden zdroj pravdy (Single Source of Truth = README.md)

1. **Výhradní úložiště kontextu projektu:**
   - Veškeré informace o projektu patří výhradně do souboru `README.md`.
   - V `README.md` se udržuje:
     - Plné znění zadání klienta a jeho požadavků.
     - Oddíl **Rozhodnutí** (řešení otevřených bodů).
     - Návrh architektury, diagramy, datový model a vazby entit.
     - Průběžné změny, se kterými přijde vyučující („klient“) na cvičení.
     - Návod na spuštění, prerekvizity a testovací scénáře.
2. **Čistota AGENTS.md:**
   - V tomto souboru (`AGENTS.md`) nesmí být žádné konkrétní informace o doméně, skladovém systému ani kódu. Patří sem pouze pravidla chování a procesní postupy.

---

## 3. Didaktická a vývojová pravidla (Pravidla PPRO)

1. **Srozumitelnost kódu má absolutní přednost:**
   - Podle pravidel předmětu student ručí za veškerý kód a u obhajoby ho musí umět přečíst, vysvětlit a na místě upravit.
   - Agent nesmí generovat nepřehledný, překomplikovaný kód ani neopodstatněné abstrakce. Každý návrh musí agent umět studentovi jednoduše a věcně vysvětlit v češtině.
2. **Přísné dodržení povinného minima:**
   - **Tři vrstvy se závislostmi jedním směrem** (žádné SQL v kontrolerech, žádné obcházení aplikační vrstvy).
   - **Relační databáze v Dockeru** s verzovanými migracemi.
   - **Minimálně 5 entit a alespoň jedna vazba M:N**.
   - **Automatizované testy** (jednotkové pro byznys logiku + integrační proti DB).
   - **Spuštění jedním příkazem** `docker compose up`.
3. **Záznam incidentů (podklad pro protokol o zacyklení):**
   - Pokud agent navrhne nefunkční řešení, dostane se do smyčky nebo narazí na chybu, situaci nezakrývá, ale pomůže ji přesně pojmenovat. Tento záznam poslouží jako podklad pro povinnou součást technické dokumentace (*Protokol o zacyklení*).
4. **Bezpečnost a data:**
   - Žádná reálná osobní data (pouze realistická syntetická data).
   - Žádná hesla, tokeny ani citlivé údaje v repozitáři (vše přes `.env` ignorovaný v `.gitignore`).
