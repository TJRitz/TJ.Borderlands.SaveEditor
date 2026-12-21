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
                Question = "Can you stack hybrid parts?",
                Answer = "Yes. Add, duplicate, and remove parts freely, duplicates included. Borderlands 3 and Wonderlands cap at 63 parts and 15 anointments or enchantments because the game caps it there and anything higher would crash the game. Borderlands 4 has no part cap in the editor."
            },
            new FaqEntry
            {
                Question = "Why do Borderlands 4 parts say Part 1, Part 2?",
                Answer = "Plain part names need Borderlands 4 game data from contributors. The game's .pak files hold that data, and donating them fills in the names. Nothing is invented."
            },
            new FaqEntry
            {
                Question = "Can you create weapons?",
                Answer = "Yes, in Borderlands 3 and Wonderlands. Pick one from the Create Weapon list in Inventory and it is built whole, ready to edit. Created weapons were tested in both games and loaded in the backpack."
            },
            new FaqEntry
            {
                Question = "What does this part do?",
                Answer = "Pick the gear and read the weapon card beside it. Every part row says what it adds in plain English, stacked copies counted, before you load into the game. Settings can move the card between Follow Theme, Original Game, and Modern colours."
            },
            new FaqEntry
            {
                Question = "The game deleted my hybrid gear. Why?",
                Answer = "Borderlands 2 and The Pre-Sequel run a sanity check on load and delete gear that could not drop. Mods > Game Patches can disable that check, with a backup first and Restore to undo it. Until then, keep hybrids in the Bank."
            },
            new FaqEntry
            {
                Question = "Is it free?",
                Answer = "Yes. Donations are welcome at paypal.me/TerryRitzXO, nobody is forced to pay."
            },
        };
    }
}
