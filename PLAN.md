\# PLAN.md — Game Market Simulator (Unity 6.3 LTS)



\## Project Overview

Singleplayer 2D economic-narrative tycoon (publisher simulator) inspired by \*Not For Broadcast\* and \*Game Dev Tycoon\*.

\- \*\*Day Phase (Office):\*\* Virtual desktop in Dark Mode on a 2D office desk. Manage indie game licenses, pricing, server budgets, and inbox offers.

\- \*\*Simulation:\*\* Instant turn-based calculation on "End Shift" with a P\&L summary report.

\- \*\*Evening Phase (Apartment):\*\* Warm dimly lit room with a smartphone UI. Chat with girlfriend Jessica, pay personal rent/bills, buy desk decorations (appear as 2D sprites on the office desk next day), and sleep to jump to the next milestone day.



\---



\## STAGE 1: MVP (Course Pass Target)

> \*\*Rule:\*\* After EVERY step below, the user must be able to run the Editor Setup tool, press \*\*Play\*\* in Unity, and visually verify a working feature.



\### Step 1: Project Skeleton, Placeholder Art \& 2D Scene Bootstrap

\*\*Goal:\*\* Establish folders, Core infrastructure, programmatic placeholder PNGs, and a working 2D scene with Office/Apartment visual switching.

\- \*\*Create:\*\*

&#x20; - `Core/EventBus.cs`, `Core/ServiceLocator.cs`, `Core/GamePhase.cs` (`Office`, `DayReport`, `Evening`, `GameOver`, `Victory`).

&#x20; - `World2D/RoomEnvironmentView.cs` (holds refs to `OfficeRoot`, `ApartmentRoot`, and 3 `DeskDecorationSlot` SpriteRenderers).

&#x20; - `Editor/PlaceholderArtGenerator.cs`: generates clean PNG sprites into `Assets/\_Project/Art/GeneratedPlaceholders/`:

&#x20;   - `bg\_office.png` (1920x1080, cool light office tones + desk silhouette + monitor frame area).

&#x20;   - `bg\_apartment.png` (1920x1080, warm dark cozy tones + lamp glow + table).

&#x20;   - `decor\_cactus.png`, `decor\_mug.png`, `decor\_figurine.png` (128x128 colored stylized icons).

&#x20;   - `avatar\_jessica.png` (128x128 placeholder portrait).

&#x20;   - Ensures TextureImporter is set to `Sprite (2D and UI)`.

&#x20; - `Editor/SceneBootstrapper.cs` (`Tools/Game Market Simulator/1. Generate Placeholders \& Setup Scene`): creates/updates `MainGame.unity` with Orthographic 2D Camera (size 5.4 for 1920x1080 at 100 PPU), `OfficeRoot`, `ApartmentRoot`, `GameBootstrap`, and `UIDocument` + `PanelSettings` (1920x1080 ScaleWithScreenSize).

\- \*\*Play Test Result:\*\* Press Play → you see the 2D Office background cleanly framed at 16:9 with zero console errors. A temporary debug UI button toggles between the cool Office background and warm Apartment background.



\### Step 2: Data Layer (ScriptableObjects) \& Pure C# Game State

\*\*Goal:\*\* Define all MVP data templates and runtime financial/calendar state, auto-populated via Editor script.

\- \*\*Create:\*\*

&#x20; - `Data/`:

&#x20;   - `GameBalanceConfigSO.cs` (starting company cash e.g. $10,000, starting personal cash e.g. $1,200, personal salary per milestone, win target e.g. $50,000 for MVP / $100,000 full, required successful games = 3).

&#x20;   - `GameOfferSO.cs` (id, title, genre, licenseCost, baseDemand, qualityScore, isMultiplayer, unlockMilestoneIndex).

&#x20;   - `DecorationItemSO.cs` (id, displayName, price, slotIndex, sprite).

&#x20;   - `DialogueNodeSO.cs` (id, milestoneIndex, senderName, messageText, 2 response choices with replyText + relationshipDelta + optional ethicsDelta).

&#x20;   - `MilestoneSO.cs` (index, dateLabel e.g. "15 Stycznia", title, daysSkipped, rentDueAmount, isSaleEvent).

&#x20;   - `GameDatabaseSO.cs` (central container holding lists of all SOs above).

&#x20; - `Simulation/`:

&#x20;   - `GameSessionState.cs` (companyCash, personalCash, reputation 0..100, currentMilestoneIndex, ownedGames list, ownedDecorIds, jessicaAffinity, unpaidRentCount).

&#x20;   - `OwnedGameRuntime.cs` (offer ref, currentPrice, serverBudget, activePlayers, totalUnitsSold, totalRevenue, currentRating 0..100, hypeDecay).

&#x20;   - `GameStateMachine.cs` (manages phase transitions and fires `PhaseChangedEvent`).

&#x20; - `Editor/MvpAssetGenerator.cs` (`Tools/Game Market Simulator/2. Generate MVP Data Assets`): generates 5 milestones, 5 indie game offers, 3 desk decorations, 4 Jessica dialogues, `GameBalanceConfig`, and links everything into `GameDatabase.asset` and `GameBootstrap`.

\- \*\*Play Test Result:\*\* Press Play → `GameBootstrap` initializes `GameSessionState` from `GameDatabaseSO` and logs initial state (Milestone 1, $10,000 company / $1,200 personal, 2 available offers) cleanly in Console.



\### Step 3: Office Monitor UI (UI Toolkit — Dark Mode OS)

\*\*Goal:\*\* Build the main daytime interface inside the monitor frame using UXML/USS.

\- \*\*Create:\*\*

&#x20; - `UI/Styles/Common.uss` \& `UI/Styles/ThemeDarkOffice.uss` (clean dark slate palette, crisp borders, readable typography, accent green/amber/red states).

&#x20; - `UI/Documents/OfficeView.uxml`:

&#x20;   - \*\*Top Bar:\*\* Date/Milestone label, Company Balance ($), Reputation (%), and prominent \*\*"Zakończ zmianę" (End Shift)\*\* button.

&#x20;   - \*\*Left/Center Panel (Katalog gier):\*\* ScrollView of owned games; each card shows title, rating, active players, \*\*Price Slider\*\* ($5–$60), and \*\*Server Budget Slider\*\* ($0–$2,000).

&#x20;   - \*\*Right Panel (Skrzynka pocztowa):\*\* Inbox list of available `GameOfferSO` emails for the current milestone, showing license cost, genre, quality hint, and \*\*"Kup licencję" (Buy License)\*\* button.

&#x20; - `Simulation/PublisherActionsService.cs` (pure C# methods: `TryBuyGameLicense`, `SetGamePrice`, `SetServerBudget`).

&#x20; - `UI/OfficeMonitorPresenter.cs` (binds UXML elements to `GameSessionState`, `PublisherActionsService`, and `EventBus`).

\- \*\*Play Test Result:\*\* Press Play → you see the Dark Mode Office OS over the 2D desk. You can buy an indie game offer from the inbox; company cash immediately drops, the offer moves to the Owned Games catalog, and you can adjust its Price and Server Budget sliders.



\### Step 4: Turn-Based Market Simulation \& P\&L Report Modal

\*\*Goal:\*\* Implement the core economic engine ("abnormal time" calculation on End Shift) and show the Profit \& Loss summary.

\- \*\*Create:\*\*

&#x20; - `Simulation/MarketSimulator.cs` (pure C#):

&#x20;   - Calculates unit sales based on `baseDemand`, `hypeDecay`, price elasticity (too expensive lowers sales), `reputation`, and `isSaleEvent` multiplier.

&#x20;   - Calculates server load vs `serverBudget`: if underfunded on multiplayer/high-demand games, triggers a server crash penalty (rating drop + reduced sales).

&#x20;   - Calculates total revenue, server expenses, net profit, updated company cash, and transfers a fixed publisher salary to `personalCash`.

&#x20;   - Produces a `DaySimulationReport` DTO (per-game breakdown + totals + incident warnings).

&#x20; - `UI/Documents/ReportModal.uxml` \& `UI/ReportModalPresenter.cs`: displays P\&L breakdown (Revenue, Server Costs, Net Profit, Rating changes, Crash alerts) and \*\*"Wróć do domu" (Go Home)\*\* button.

\- \*\*Play Test Result:\*\* Press Play → buy a game, set a price, click "Zakończ zmianę" → P\&L modal appears showing realistic units sold, revenue, server expenses, and updated rating. Clicking "Wróć do domu" switches the 2D scene to the warm Apartment background.



\### Step 5: Evening Smartphone UI (Jessica Chat, Bills, Decor Shop) \& Full Loop

\*\*Goal:\*\* Complete the daytime ↔ evening loop, personal finance pressure, narrative chat, and 2D desk decoration progression.

\- \*\*Create:\*\*

&#x20; - `UI/Styles/ThemeEveningPhone.uss` \& `UI/Documents/EveningPhoneView.uxml`:

&#x20;   - Centered smartphone frame with 3 tabs:

&#x20;     1. \*\*Czat (Jessica):\*\* shows avatar, current milestone message, 2 interactive reply buttons, and Jessica's immediate response.

&#x20;     2. \*\*Bank (Konto prywatne):\*\* shows personal balance, current Rent/Bill due, and \*\*"Opłać rachunek"\*\* button (with paid/unpaid indicator).

&#x20;     3. \*\*Sklep (Dekoracje):\*\* lists the 3 desk items (Kaktus, Kubek, Figurka) with prices and \*\*"Kup"\*\* button.

&#x20;   - Bottom button: \*\*"Idź spać" (Sleep \& Next Milestone)\*\*.

&#x20; - `Simulation/EveningActionsService.cs` (pure C#: `PayRent`, `BuyDecoration`, `SelectDialogueChoice`, `AdvanceToNextMilestone`).

&#x20; - `UI/SmartphonePresenter.cs` \& wire `RoomEnvironmentView.cs` to listen for `DecorationPurchasedEvent` / `PhaseChangedEvent` so bought sprites appear on the 2D office desk.

\- \*\*Play Test Result:\*\* Press Play → finish Day 1 → in the Apartment, reply to Jessica, pay rent, buy the Cactus decoration, click "Idź spać" → transition back to Day 2 Office, new offers arrive in inbox, AND the Cactus 2D sprite is visibly sitting on the office desk!



\### Step 6: Win/Loss Conditions, Screen Fader \& Full MVP Verification

\*\*Goal:\*\* Close the game loop so a full playable session ends cleanly in Victory or Game Over with a Restart option.

\- \*\*Create:\*\*

&#x20; - `Simulation/VictoryLossEvaluator.cs` (pure C#):

&#x20;   - \*\*Game Over:\*\* Company cash < $0 after simulation OR unpaid rent/eviction when sleeping without paying.

&#x20;   - \*\*Victory:\*\* Reached target company capital + released >= 3 successful games (or survived final MVP milestone with positive metrics).

&#x20;   - Computes basic \*\*Wynik Wydawcy (Publisher Score)\*\*.

&#x20; - `UI/Documents/EndGameOverlay.uxml` \& `UI/EndGamePresenter.cs` (shows Victory/Defeat reason, Publisher Score breakdown, and \*\*"Zagraj ponownie" (Restart)\*\* button).

&#x20; - `World2D/ScreenFader.cs` (smooth alpha fade on Office ↔ Apartment transitions via UI Toolkit overlay).

\- \*\*Play Test Result:\*\* Complete a full 5-milestone run to Victory (and test going bankrupt to trigger Game Over). Clicking "Zagraj ponownie" cleanly resets all cash, games, desk sprites, and returns to Milestone 1.



\---



\## STAGE 2: Core Gameplay Expansion (Post-MVP)

1\. \*\*3-Chapter Campaign Content:\*\* Expand `MvpAssetGenerator` / JSON tables to 12–15 milestones covering Chapter 1 (Start-up), Chapter 2 (Scaling \& Server Crisis), Chapter 3 (Corporation Finale).

2\. \*\*Ethical Dilemmas \& Monetization:\*\* Add toggles per game (Aggressive Microtransactions, Crunch/Buggy Release, Fair Dev Revenue Share) affecting short-term cash vs long-term reputation \& reviews.

3\. \*\*Competitor AI (Corporations):\*\* Time-limited offers (poached by rival corp if ignored) and rival price wars reducing demand during launches.

4\. \*\*Bank Loan System:\*\* Monthly loan installments + overdue fines.

5\. \*\*Jessica Relationship Arc \& Kitten Photos:\*\* Branching messages based on `jessicaAffinity`, work-life choices, and multiple campaign endings.

6\. \*\*Achievements (5 GDD Achievements) \& Rewards:\*\* Tracking system granting real gameplay buffs (10% server discount, 15% cheaper licenses, Early Access offers, satirical office poster).

7\. \*\*Save / Load System:\*\* JSON serialization of `GameSessionState` to `PlayerPrefs`.



\## STAGE 3: Polish \& Release

1\. \*\*Final 2D Art Drop-in:\*\* Replace generated placeholders in `Assets/\_Project/Art/` with final office/apartment illustrations, desk sprites, and Jessica portraits.

2\. \*\*Sales Charts (`Painter2D`):\*\* Add live line charts in the Office Monitor showing sales/player history per game.

3\. \*\*Audio Manager:\*\* Office ambient music + mechanical click/email/alarm/bank SFX; Evening piano + rain + phone vibration SFX.

4\. \*\*Main Menu, Pause \& Settings:\*\* Volume sliders, New Game / Continue, and WebGL/Windows build configuration.

