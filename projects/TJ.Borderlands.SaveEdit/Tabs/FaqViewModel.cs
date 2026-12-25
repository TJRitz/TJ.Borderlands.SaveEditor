/* Copyright (c) 2026 TJ Ritz
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// Added 2026-12-21 (Terry): the FAQ is its own section in the
// editor, not just a README page. Common questions, short plain
// answers. The same answers live in the README FAQ; keep the two
// in sync when one changes.

using System.Collections.Generic;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(FaqViewModel))]
    internal class FaqViewModel : TjPropertyChangedBase
    {
        public class FaqEntry
        {
            public string Question { get; set; }
            public string Answer { get; set; }
        }

        public List<FaqEntry> Entries
        {
            get { return AllEntries; }
        }

        public static readonly List<FaqEntry> AllEntries = new List<FaqEntry>
        {
            new FaqEntry
            {
                Question = "Which games can you edit?",
                Answer = "Borderlands 1, Borderlands 2, The Pre-Sequel, Borderlands 3, Wonderlands, and Borderlands 4 — same Character, Inventory, Progress, and Profile sections for every game."
            },
            new FaqEntry
            {
                Question = "Are your saves backed up?",
                Answer = "Yes. Your saves are backed up automatically every time you open them, before anything writes. Settings > Your Files shows where the backups live."
            },
            new FaqEntry
            {
                Question = "Borderlands 1: original or GOTY Enhanced?",
                Answer = "Both. Pick your edition beside the game selector. Golden Keys exist only in GOTY Enhanced, so the editor never writes them into an original-edition save."
            },
            new FaqEntry
            {
                Question = "Borderlands 1: what can you edit?",
                Answer = "Your character, skills, proficiencies, missions, challenges, fast travel, backpack, and Moxxi's Underdome bank. Weapon and item parts use plain names and real part tables."
            },
            new FaqEntry
            {
                Question = "Borderlands 1: why did the game clamp my ammo or backpack?",
                Answer = "The game has its own ammo and backpack limits. The editor warns in plain words when a number is over what the game can hold, instead of letting it overflow or crash."
            },
            new FaqEntry
            {
                Question = "Borderlands 2: what can you edit?",
                Answer = "Your character, skills, missions, backpack, bank, profile, Golden Keys, Badass Rank, tokens, and bonus stats. Part rows say what each part does, and the weapon card rates the roll."
            },
            new FaqEntry
            {
                Question = "Borderlands 2: why did the game delete my hybrid gear?",
                Answer = "Borderlands 2 runs a sanity check on load and deletes gear that could not drop. Mods > Game Patches can disable that check, with a backup first and Restore to undo it. Until then, keep hybrids in the Bank."
            },
            new FaqEntry
            {
                Question = "Borderlands 2 and Pre-Sequel: what is TJ's Perfect?",
                Answer = "A one-click preset that sets the sight, grip, stock, and accessory choices TJ picked for each weapon type. It works on selected gear in Backpack and Bank."
            },
            new FaqEntry
            {
                Question = "Pre-Sequel: what is different?",
                Answer = "Lasers and Oz Kits are in Inventory like any other gear, with plain part names and effects. Your profile, Golden Keys, Badass Rank, tokens, and bonus stats edit the same way as Borderlands 2."
            },
            new FaqEntry
            {
                Question = "Pre-Sequel: why did the game delete my hybrid gear?",
                Answer = "The Pre-Sequel runs the same sanity check as Borderlands 2. Disable it in Mods > Game Patches, or keep hybrids in the Bank until you do."
            },
            new FaqEntry
            {
                Question = "Borderlands 2 and Pre-Sequel: can you use item codes?",
                Answer = "Yes. Copy and paste codes for weapons and items, and convert saves between platforms the editor supports. Console containers still need to be unlocked outside the editor first."
            },
            new FaqEntry
            {
                Question = "Borderlands 3: what can you edit?",
                Answer = "Your character, Money, Eridium, backpack, bank, Lost Loot, Mayhem, anointments, Guardian Rank, Golden Keys, Diamond Keys, and Vault Card keys. Skills-tree and mission editing arrive later."
            },
            new FaqEntry
            {
                Question = "Wonderlands: what can you edit?",
                Answer = "Your Fate Maker, Money, Moon Orbs, Lost Souls, Hero Stats, backpack, bank, Lost Loot, Chaos level, enchantments, Skeleton Keys, and Myth Rank. Skills-tree and mission editing arrive later."
            },
            new FaqEntry
            {
                Question = "Wonderlands: can you set Ascended directly?",
                Answer = "Yes. Pick Ascended in the Chaos tier picker. No rerolling needed."
            },
            new FaqEntry
            {
                Question = "Borderlands 3 and Wonderlands: can you create weapons?",
                Answer = "Yes. Pick one from the Create Weapon list in Inventory, your Profile bank, or Lost Loot, then edit its level, parts, and Mayhem or Chaos tier before you save. Created weapons were tested in both games and loaded in the backpack."
            },
            new FaqEntry
            {
                Question = "Borderlands 4: what can you edit?",
                Answer = "Your character, Cash, Eridium, ammo, specialization, backpack, equipped gear, Lost Loot, bank, difficulty, True Mode, Mayhem, Vault Hunter levels, and Vault Card tokens. Skills-tree and mission editing arrive later."
            },
            new FaqEntry
            {
                Question = "Borderlands 4: is it safe to edit?",
                Answer = "Be careful. Edited Borderlands 4 saves have not been tested in the real game yet, so the game may drop an item or refuse a save it does not like. Your original save is backed up automatically before anything writes — keep that backup until your edited save loads in game."
            },
            new FaqEntry
            {
                Question = "Borderlands 4: how can you help?",
                Answer = "Open your Borderlands 4 save in the editor, pick an item in Inventory or your Profile bank, click Copy Code, and donate the code on GitHub. Serials only — never post your save files or your account folder name. More serials means more real data to check part names and catch anything new."
            },
            new FaqEntry
            {
                Question = "Borderlands 4: do parts have plain names?",
                Answer = "Yes. You can see every part by its plain name — Barrel 01, Grip, firmware and stats included — with its stored id beside it, plus each item's rarity, named legendary name, and generated shield, enhancement, and licensed-part gun prefix names, like Nova Emollient, Vindictive Quencher, and Ricocheting. The names come from Borderlands 4 part data and were checked against donated saves, so nothing is invented."
            },
            new FaqEntry
            {
                Question = "Can you stack hybrid parts?",
                Answer = "Yes. Add, duplicate, and remove parts freely, duplicates included. Borderlands 3 and Wonderlands cap at 63 parts and 15 anointments or enchantments because the game caps it there and anything higher would crash the game. Borderlands 4 has no part cap in the editor."
            },
            new FaqEntry
            {
                Question = "What does this part do?",
                Answer = "Pick the gear and read the weapon card beside it. Every part row says what it adds in plain English, stacked copies counted, before you load into the game. Settings can move the card between Follow Theme, Original Game, and Modern colours."
            },
            new FaqEntry
            {
                Question = "Where are mods?",
                Answer = "Mods holds Game Patches, Text Mods, and SDK Mods for the games they apply to. The Mods page follows the game you picked, so you never see another game's patches under your selection."
            },
            new FaqEntry
            {
                Question = "Is it free?",
                Answer = "Yes. Donations are welcome at paypal.me/TerryRitzXO, nobody is forced to pay."
            },
        };
    }
}
