# Ashe's Realtor

A Dalamud plugin for Free Company estate handovers in Final Fantasy XIV. The FC keeps its estate when its master changes. Ashe's Realtor helps players find the FC, agree on a gil price, and track the handover.

## Install in Dalamud

1. Enter `/xlsettings` in FFXIV, open **Experimental**, and find **Custom Plugin Repositories**.
2. Paste the address below into an empty row. Click **+**, ensure the row is enabled, and choose **Save and Close**.

   ```text
   https://raw.githubusercontent.com/maryamaahmed1991/AsheRealtor/main/repo.json
   ```

3. Enter `/xlplugins`, search for **Ashe's Realtor**, and click **Install**. Open the plugin with `/asherealtor`.

## V1 scope

| Player | Intended workflow |
| --- | --- |
| Seller | Check the FC estate address and the current character's master status in game. Review the public address, opening bid, optional Buy Now price, and closing time before listing. |
| Buyer | Browse open FC listings by home world, district, ward and plot. Place a higher bid or take the listed Buy Now price. See which bid was accepted. |
| Both | See the selected buyer, confirm that the buyer has joined the FC, and track when the buyer can receive the master rank. Complete the leadership transfer in game and record the outcome. |

The membership clock starts when the winning character joins the FC. An existing member may already have qualifying tenure. The proposed tracker shows the earliest eligible time, records the source of the join date, and handles a departure and rejoin as a new membership period. Auction close, eligibility, payment, and completed handover are separate events. Square Enix requires at least 30 days of FC membership for the incoming master. Its housing policy also lists acquiring a plot with the intent to resell as prohibited. [Patch 6.1 notes](https://na.finalfantasyxiv.com/lodestone/topics/detail/c73cd284013587066d8f9e697fab1db9f007372c) · [Prohibited activities](https://support.na.square-enix.com/faqarticle.php?id=5382&kid=68216)

## Current development build

Open `/asherealtor` for **Buy**, **Rent**, and **Sell**.

**Buy** and **Rent** have separate searches labeled **Dummy data**. The catalogue contains 15 fictional FC handovers and 15 rental access offers across Cactuar, Balmung, and Odin. Start on Cactuar in Mist to see several examples at once. Filter by world, district, ward, division, and one or more property types. Search by name or address, or sort by price. The rental price covers the displayed term.

The map uses housing coordinates and textures from your FFXIV installation. The main division shows plots 1–30 and the subdivision shows 31–60. **A** marks the apartment building in each division. Gold stars identify open dummy auctions, and the rental view highlights matching rental listings. Click a pin to narrow the results to that location, then open a listing card for details. **All wards** includes matching addresses in every ward. Drag the map to pan, use **+** or **-** to zoom, and **Fit** to return to the full division. Smaller windows offer **Map** and **List** views. Where plot numbers would overlap, hover a dot or zoom in to read the number.

Open a listing card for the full-width property page. Its gallery shows sample game imagery. Select a photo to view it at a larger size. The summary shows the price, address and property features, including furnishings and, for certain FC estates, submersibles. Rental pages show the price and the term it covers. **Back to listings** restores your search, and **Show on map** returns to the selected location.

Buy listings show the current bid (or opening bid), a live countdown and a local-time bid history below the description. Some sample auctions already have bids. Choose a demo bidder to place a higher bid or use **Buy Now** at the listed price. Closing the detail view keeps the auction clock running. At the deadline, or when someone uses Buy Now, the auction closes and its star disappears if it was the last open match on that plot. The fictional bids and results last for the current plugin session. Rental listings describe example venue access and have no booking or payment action.

Under **Sell**, **FC listing draft** reads the character's FC estate slot on demand. For the master check, open the game's Free Company window on the Members tab and show the page containing the current character. The reader compares the FC profile and roster with the logged-in character's identity on their home world. The status line explains missing evidence.

**Save local draft** repeats the check before saving prices. Each draft belongs to one character, FC and plot in that instance's `AsheRealtor` Dalamud configuration. The saved prices reload when the character checks the same estate again. The check is a local observation. A public marketplace needs its own way to establish trust in a seller.

**Auction preview** runs a rehearsal with two fictional bidders. Use the draft prices, or try the example prices of 100 and 500 gil with an empty draft. Place bids, use Buy Now, or jump to the closing time to see the result. All bids stay in the rehearsal session.

Public discovery, bids from other clients and membership tracking are upcoming work. Shared auctions need one authority to order competing actions, enforce the deadline, and prevent two buyers winning. Before choosing hosting, validate the live ownership signals and design seller corroboration, bidder identity, retry handling, and handover confirmation. PaissaHouse covers crowdsourced plot availability. This plugin uses the installed Dalamud libraries directly and has no PaissaHouse dependency. [PaissaHouse](https://github.com/zhudotexe/FFXIV_PaissaHouse)

## Build and test

Use a Windows .NET 10 SDK and the API 15 Dalamud development assemblies. Run from the repository root.

```powershell
.\scripts\Build.ps1 -Offline
```

The offline option uses an already-populated NuGet cache. On a fresh machine, omit `-Offline` to restore packages. The script runs the core tests, builds Release, validates the manifest and package contents, and writes `artifacts/AsheRealtor-<version>.zip`. The entry assembly is `src/AsheRealtor/bin/Release/AsheRealtor.dll`. For a live test, add that DLL to Dalamud's Dev Plugin Locations and load Ashe's Realtor from the developer plugins list.

For a release, pass the version you built to `.\scripts\New-Repository.ps1`, for example `.\scripts\New-Repository.ps1 -Version 0.3.1.0`. The script generates `repo.json` from the manifest inside the matching ZIP and prints the ZIP's SHA-256. Upload that same ZIP to the corresponding `v<version>` GitHub release and verify the asset digest before publishing the generated feed to `main`.

## First in-game checks

1. As the FC master on your home world, open the Members tab, run `/asherealtor`, and choose **Sell → FC listing draft**. Compare world, district, ward and plot with the in-game FC Estate panel. Enter prices, save a draft, then close and reopen the Realtor window and confirm the saved values.
2. On an ordinary member of the same FC, check the same address. The master check should identify another master and disable saving. A personal estate alone should never produce an FC draft.
3. Close Members, examine a different FC profile, or visit another world. Check again. Missing evidence should disable saving and explain which screen or world to return to. Switch characters and verify that the previous character's prices cannot be saved under the new identity.
4. In Auction preview, have Rowan place the opening bid, then have Wren enter the same bid and a higher one. Jump to the deadline and check the winner. Reset and try Buy Now, then reset and close an empty auction.

If an estate check differs from the game, record the in-game screen, the displayed Realtor status and which address field differs. Character identifiers and configuration files are unnecessary for this check.
