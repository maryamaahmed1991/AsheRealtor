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
| Seller | Check the estate address and FC master status privately. List under a pseudonym, sharing the world, district, size, auction terms and property description. |
| Buyer | Browse FC handover listings by world, district and size. Bid under a pseudonym or take the Buy Now price, then see which bid was accepted. |
| Both | See the selected buyer, confirm that the buyer has joined the FC, and track when the buyer can receive the master rank. Complete the leadership transfer in game and record the outcome. |

The membership clock starts when the winning character joins the FC. An existing member may already have qualifying tenure. The proposed tracker shows the earliest eligible time, records the source of the join date, and handles a departure and rejoin as a new membership period. Auction close, eligibility, payment, and completed handover are separate events. Square Enix requires at least 30 days of FC membership for the incoming master. Its housing policy also lists acquiring a plot with the intent to resell as prohibited. [Patch 6.1 notes](https://na.finalfantasyxiv.com/lodestone/topics/detail/c73cd284013587066d8f9e697fab1db9f007372c) · [Prohibited activities](https://support.na.square-enix.com/faqarticle.php?id=5382&kid=68216)

## Current development build

Open `/asherealtor` and choose a pseudonym to enter **Buy**, **Rent**, and **Sell**. This applies on first use and when upgrading from an older version. The name stays in this Dalamud configuration alongside any existing drafts. Choose a fresh name if you want to keep your character and FC private.

**Buy → For Sale by Owner** and **Rent** are labeled **Dummy data**. There are 15 fictional FC handovers and 15 rental access offers across Cactuar, Balmung, and Odin. Start on Cactuar in Mist. Each owner listing gives the seller's pseudonym, world, district and size. Ward, plot and division are absent from the owner catalogue, filters and maps. Distinctive photos, listing text and familiar pseudonyms can still identify a seller.

**Buy → Housing Lottery** reads community reports from PaissaDB. Select a world and district to see plots reported in the entry phase with a future deadline that accept Free Company entries. Mixed FC and individual wards qualify. Blue diamonds mark the matching plots. The detail shows the fixed price, local deadline, observed entries when available, and the last observation time. Enter at the plot's placard in game. A lottery report tells you the plot's availability. Its vacancy could have resulted from auto-demolition, relinquishment, or relocation. [PaissaDB data fields](https://github.com/zhudotexe/FFXIV_PaissaDB#openplotdetail) · [Official housing guide](https://na.finalfantasyxiv.com/lodestone/playguide/contentsguide/housing_land/)

Realtor reads one district on demand and reuses successful responses for 15 minutes. Changing local filters uses the same report. **All worlds** prompts you to select one world. A failed refresh displays a retry time and identifies any cached report still in view. Plots drop out when their reported entry deadline passes. Only the world and district IDs are included in the request URL. The integration uses the public API directly and works without a separate PaissaHouse installation. [PaissaDB integration guidance](https://github.com/zhudotexe/FFXIV_PaissaDB#api-specification)

The **Housing Lottery** and **Rent** maps use coordinates and textures from your FFXIV installation. The main division shows plots 1–30 and the subdivision shows 31–60. **A** marks the apartment building on the rental map. Select a pin to find matching listings. **All wards** includes matching addresses across wards. Drag to pan, use **+** or **-** to zoom, and **Fit** to return to the full division. Smaller windows offer **Map** and **List** views. Where plot numbers overlap, hover a dot or zoom in to read the number.

Open an owner or rental card to see its full gallery, price, location and features. Some FC estates have furnishings and submersibles. Select a photo to enlarge the sample game imagery. **Back to listings** restores your search. Rental pages also show the address and the term covered by the price. **Show on map** on a rental page returns to its location.

Owner listings show the current bid (or opening bid), a live countdown and a local-time bid history below the description. Place a bid under your pseudonym or use **Buy Now**. The auction clock keeps running when you leave the page. The deadline or a Buy Now purchase closes the auction. These bids and results last for the current plugin session. Rental listings demonstrate venue access and rental terms.

Under **Sell**, **FC listing draft** reads the character's FC estate slot on demand. For the master check, open the game's Free Company window on the Members tab and show the page containing the current character. The reader compares the FC profile and roster with the logged-in character's identity on their home world. The status line explains missing evidence.

**Save local draft** repeats the check before saving prices. The exact estate address and verification identifiers stay on the seller's client. The saved prices reload when the same character checks the same FC estate again. Saving a draft does not publish it. A shared marketplace will need its own way to establish trust in a seller.

**Auction preview** runs a rehearsal with two fictional bidders. Use the draft prices, or try the example prices of 100 and 500 gil with an empty draft. Place bids, use Buy Now, or jump to the closing time to see the result. All bids stay in the rehearsal session.

Public owner listings, bids from other clients and membership tracking are upcoming work. Shared auctions need one authority to order competing actions, enforce the deadline, and prevent two buyers winning. Before choosing hosting, validate the live ownership signals and design seller corroboration, bidder identity, retry handling, and handover confirmation.

## Build and test

Use a Windows .NET 10 SDK and the API 15 Dalamud development assemblies. Run from the repository root.

```powershell
.\scripts\Build.ps1 -Offline
```

The offline option uses an already-populated NuGet cache. On a fresh machine, omit `-Offline` to restore packages. The script runs the core tests, builds Release, validates the manifest and package contents, and writes `artifacts/AsheRealtor-<version>.zip`. The entry assembly is `src/AsheRealtor/bin/Release/AsheRealtor.dll`. For a live test, add that DLL to Dalamud's Dev Plugin Locations and load Ashe's Realtor from the developer plugins list.

For a release, pass the version you built to `.\scripts\New-Repository.ps1`, for example `.\scripts\New-Repository.ps1 -Version 0.4.0.0`. The script generates `repo.json` from the manifest inside the matching ZIP and prints the ZIP's SHA-256. Upload that same ZIP to the corresponding `v<version>` GitHub release and verify the asset digest before publishing the generated feed to `main`.

## First in-game checks

1. Open `/asherealtor` and choose a pseudonym. As the FC master on your home world, open the Members tab and choose **Sell → FC listing draft**. Compare the privately displayed world, district, ward and plot with the in-game FC Estate panel. Enter prices, save a draft, then close and reopen the Realtor window and confirm the saved values.
2. On an ordinary member of the same FC, check the same address. The master check should identify another master and disable saving. A personal estate alone should never produce an FC draft.
3. Close Members, examine a different FC profile, or visit another world. Check again. Missing evidence should disable saving and explain which screen or world to return to. Switch characters and verify that the previous character's prices cannot be saved under the new identity.
4. In Auction preview, have Rowan place the opening bid, then have Wren enter the same bid and a higher one. Jump to the deadline and check the winner. Reset and try Buy Now, then reset and close an empty auction.

If an estate check differs from the game, record the in-game screen, the displayed Realtor status and which address field differs. Character identifiers and configuration files are unnecessary for this check.
