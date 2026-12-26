using System;
using System.Collections.Generic;

namespace SoloStone.ClassicAi
{
    // Inside the namespace, so that these names win over the game client's own global types (Card, Entity, ...).
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;

    internal enum CardKind : byte { Minion, Spell, Weapon }

    // Keywords and states of a minion in the simulator (Minion.Flags).
    internal static class Flag
    {
        internal const int Taunt = 1, DivineShield = 2, Stealth = 4, Charge = 8, Windfury = 16, Frozen = 32, Silenced = 64;
        internal const int Sick = 128;          // may not attack yet
        internal const int Doomed = 256;        // dies when the turn ends (Power Overwhelming)
        internal const int Borrowed = 512;      // goes back at the end of the turn (Shadow Madness)
        internal const int Nightmare = 1024, Concealed = 2048;
        internal const int Immune = 8192;       // until the turn ends (Bestial Wrath)
        internal const int ImmuneForGood = 16384;   // a copy of an Immune minion: no turn end takes it away
        internal const int ConcealedByFoe = 32768;    // with Concealed: taken over, so it ends as the other side's turn starts
        internal const int Dead = 4096;         // destroyed, waiting for the next death step
    }

    // The cards the simulator has rules for, by index. A card's printed facts are read once from the engine.
    //
    // The order is part of the network file: never reorder or remove an entry. NetworkCards is how many of them the
    // network has a row for; a card added later goes at the end, and the network does not know it until it is trained.
    internal static class ClassicCards
    {
        // Ids without the VAN_ prefix of the Classic printings.
        internal static readonly string[] Ids =
        {
            "CS1_112", "CS1_113", "CS1_129", "CS1_130", "CS2_004", "CS2_005", "CS2_009", "CS2_011", "CS2_012",
            "CS2_013", "CS2_022", "CS2_023", "CS2_024", "CS2_026", "CS2_027", "CS2_028", "CS2_029", "CS2_031",
            "CS2_032", "CS2_033", "CS2_042", "CS2_045", "CS2_046", "CS2_057", "CS2_062", "CS2_064", "CS2_065",
            "CS2_072", "CS2_073", "CS2_074", "CS2_075", "CS2_076", "CS2_080", "CS2_084", "CS2_087", "CS2_088",
            "CS2_089", "CS2_091", "CS2_092", "CS2_093", "CS2_094", "CS2_097", "CS2_105", "CS2_106", "CS2_108",
            "CS2_112", "CS2_114", "CS2_117", "CS2_119", "CS2_120", "CS2_124", "CS2_125", "CS2_142", "CS2_146",
            "CS2_147", "CS2_171", "CS2_173", "CS2_179", "CS2_181", "CS2_182", "CS2_188", "CS2_196", "CS2_197",
            "CS2_200", "CS2_203", "CS2_221", "CS2_222", "CS2_227", "CS2_232", "CS2_233", "CS2_234", "CS2_235",
            "CS2_236", "CS2_237", "DS1_070", "DS1_175", "DS1_178", "DS1_183", "DS1_184", "DS1_185", "DS1_188",
            "DS1_233", "EX1_002", "EX1_004", "EX1_005", "EX1_007", "EX1_008", "EX1_010", "EX1_012", "EX1_014",
            "EX1_015", "EX1_016", "EX1_017", "EX1_019", "EX1_020", "EX1_023", "EX1_028", "EX1_029", "EX1_032",
            "EX1_043", "EX1_045", "EX1_046", "EX1_048", "EX1_049", "EX1_050", "EX1_055", "EX1_058", "EX1_066",
            "EX1_067", "EX1_080", "EX1_084", "EX1_089", "EX1_091", "EX1_093", "EX1_095", "EX1_096", "EX1_097",
            "EX1_105", "EX1_110", "EX1_116", "EX1_124", "EX1_128", "EX1_129", "EX1_130", "EX1_131", "EX1_133",
            "EX1_134", "EX1_136", "EX1_144", "EX1_145", "EX1_154", "EX1_160", "EX1_162", "EX1_164", "EX1_165",
            "EX1_166", "EX1_169", "EX1_173", "EX1_178", "EX1_238", "EX1_241", "EX1_245", "EX1_246", "EX1_247",
            "EX1_248", "EX1_249", "EX1_250", "EX1_258", "EX1_259", "EX1_274", "EX1_275", "EX1_277", "EX1_278",
            "EX1_279", "EX1_284", "EX1_287", "EX1_289", "EX1_294", "EX1_295", "EX1_298", "EX1_302", "EX1_303",
            "EX1_308", "EX1_309", "EX1_310", "EX1_316", "EX1_319", "EX1_323", "EX1_332", "EX1_334", "EX1_335",
            "EX1_339", "EX1_341", "EX1_349", "EX1_350", "EX1_354", "EX1_355", "EX1_362", "EX1_363", "EX1_366",
            "EX1_371", "EX1_382", "EX1_383", "EX1_384", "EX1_391", "EX1_392", "EX1_393", "EX1_396", "EX1_398",
            "EX1_399", "EX1_400", "EX1_402", "EX1_405", "EX1_407", "EX1_408", "EX1_409", "EX1_410", "EX1_411",
            "EX1_412", "EX1_414", "EX1_531", "EX1_533", "EX1_534", "EX1_536", "EX1_537", "EX1_538", "EX1_539",
            "EX1_543", "EX1_544", "EX1_554", "EX1_556", "EX1_557", "EX1_558", "EX1_559", "EX1_561", "EX1_563",
            "EX1_564", "EX1_565", "EX1_567", "EX1_571", "EX1_572", "EX1_573", "EX1_575", "EX1_581", "EX1_590",
            "EX1_591", "EX1_593", "EX1_594", "EX1_603", "EX1_604", "EX1_606", "EX1_607", "EX1_608", "EX1_609",
            "EX1_610", "EX1_611", "EX1_612", "EX1_613", "EX1_617", "EX1_619", "EX1_620", "EX1_621", "EX1_622",
            "EX1_623", "EX1_624", "EX1_625", "NEW1_007", "NEW1_008", "NEW1_010", "NEW1_011", "NEW1_012", "NEW1_018",
            "NEW1_019", "NEW1_020", "NEW1_021", "NEW1_022", "NEW1_023", "NEW1_026", "NEW1_030", "NEW1_031",
            "NEW1_036", "NEW1_041", "CS2_013t", "CS2_050", "CS2_051", "CS2_052", "NEW1_009", "CS2_082", "CS2_101t",
            "CS2_boar", "CS2_mirror", "CS2_tk1", "hexfrog", "skele21", "DREAM_01", "DREAM_02", "DREAM_03",
            "DREAM_04", "DREAM_05", "EX1_014t", "EX1_110t", "EX1_116t", "EX1_130a", "EX1_131t", "EX1_158t",
            "EX1_160t", "EX1_165t1", "EX1_165t2", "EX1_323w", "EX1_383t", "EX1_398t", "EX1_409t", "EX1_534t",
            "EX1_538t", "EX1_554t", "EX1_573t", "EX1_tk11", "EX1_tk9", "EX1_tk34", "GAME_005", "NEW1_026t",
            "NEW1_032", "NEW1_033", "NEW1_034",
            // The rest of the Classic set and what it can make.
            "CS2_007", "CS2_008", "EX1_155", "EX1_158", "EX1_161", "EX1_570", "EX1_578", "EX1_549", "CS2_025",
            "tt_010", "EX1_132", "EX1_360", "EX1_365", "EX1_379", "CS2_003", "EX1_345", "EX1_626", "CS2_077",
            "EX1_126", "EX1_137", "EX1_522", "NEW1_004", "NEW1_005", "NEW1_014", "CS2_037", "CS2_038", "CS2_039",
            "CS2_041", "CS2_053", "EX1_243", "EX1_244", "EX1_251", "EX1_587", "CS2_059", "CS2_061", "CS2_063",
            "EX1_301", "EX1_304", "EX1_306", "EX1_312", "EX1_313", "EX1_315", "EX1_317", "EX1_320", "EX1_596",
            "NEW1_003", "CS2_103", "CS2_104", "CS1_042", "CS1_069", "CS2_118", "CS2_121", "CS2_122", "CS2_127",
            "CS2_131", "CS2_141", "CS2_150", "CS2_151", "CS2_155", "CS2_161", "CS2_162", "CS2_168", "CS2_169",
            "CS2_172", "CS2_186", "CS2_187", "CS2_189", "CS2_201", "CS2_213", "CS2_226", "CS2_231", "DS1_055",
            "EX1_001", "EX1_006", "EX1_009", "EX1_011", "EX1_021", "EX1_025", "EX1_033", "EX1_044", "EX1_057",
            "EX1_059", "EX1_062", "EX1_076", "EX1_082", "EX1_083", "EX1_085", "EX1_100", "EX1_102", "EX1_103",
            "EX1_112", "EX1_170", "EX1_283", "EX1_390", "EX1_506", "EX1_507", "EX1_508", "EX1_509", "EX1_560",
            "EX1_562", "EX1_577", "EX1_582", "EX1_583", "EX1_584", "EX1_586", "EX1_595", "EX1_597", "EX1_614",
            "EX1_616", "NEW1_016", "NEW1_017", "NEW1_024", "NEW1_025", "NEW1_027", "NEW1_029", "NEW1_037",
            "NEW1_038", "NEW1_040", "PRO_001", "tt_004", "EX1_tk28", "EX1_tk29", "EX1_finkle", "EX1_598",
            "EX1_506a", "CS2_152", "EX1_025t", "NEW1_040t", "EX1_614t", "EX1_345t", "tt_010a", "Mekka1", "Mekka2",
            "Mekka3", "Mekka4", "Mekka4t", "PRO_001a", "PRO_001b", "PRO_001c", "PRO_001at",
        };

        // The same entries by name.
        internal const int
            CS1_112 = 0, CS1_113 = 1, CS1_129 = 2, CS1_130 = 3, CS2_004 = 4, CS2_005 = 5, CS2_009 = 6, CS2_011 = 7,
            CS2_012 = 8, CS2_013 = 9, CS2_022 = 10, CS2_023 = 11, CS2_024 = 12, CS2_026 = 13, CS2_027 = 14,
            CS2_028 = 15, CS2_029 = 16, CS2_031 = 17, CS2_032 = 18, CS2_033 = 19, CS2_042 = 20, CS2_045 = 21,
            CS2_046 = 22, CS2_057 = 23, CS2_062 = 24, CS2_064 = 25, CS2_065 = 26, CS2_072 = 27, CS2_073 = 28,
            CS2_074 = 29, CS2_075 = 30, CS2_076 = 31, CS2_080 = 32, CS2_084 = 33, CS2_087 = 34, CS2_088 = 35,
            CS2_089 = 36, CS2_091 = 37, CS2_092 = 38, CS2_093 = 39, CS2_094 = 40, CS2_097 = 41, CS2_105 = 42,
            CS2_106 = 43, CS2_108 = 44, CS2_112 = 45, CS2_114 = 46, CS2_117 = 47, CS2_119 = 48, CS2_120 = 49,
            CS2_124 = 50, CS2_125 = 51, CS2_142 = 52, CS2_146 = 53, CS2_147 = 54, CS2_171 = 55, CS2_173 = 56,
            CS2_179 = 57, CS2_181 = 58, CS2_182 = 59, CS2_188 = 60, CS2_196 = 61, CS2_197 = 62, CS2_200 = 63,
            CS2_203 = 64, CS2_221 = 65, CS2_222 = 66, CS2_227 = 67, CS2_232 = 68, CS2_233 = 69, CS2_234 = 70,
            CS2_235 = 71, CS2_236 = 72, CS2_237 = 73, DS1_070 = 74, DS1_175 = 75, DS1_178 = 76, DS1_183 = 77,
            DS1_184 = 78, DS1_185 = 79, DS1_188 = 80, DS1_233 = 81, EX1_002 = 82, EX1_004 = 83, EX1_005 = 84,
            EX1_007 = 85, EX1_008 = 86, EX1_010 = 87, EX1_012 = 88, EX1_014 = 89, EX1_015 = 90, EX1_016 = 91,
            EX1_017 = 92, EX1_019 = 93, EX1_020 = 94, EX1_023 = 95, EX1_028 = 96, EX1_029 = 97, EX1_032 = 98,
            EX1_043 = 99, EX1_045 = 100, EX1_046 = 101, EX1_048 = 102, EX1_049 = 103, EX1_050 = 104, EX1_055 = 105,
            EX1_058 = 106, EX1_066 = 107, EX1_067 = 108, EX1_080 = 109, EX1_084 = 110, EX1_089 = 111, EX1_091 = 112,
            EX1_093 = 113, EX1_095 = 114, EX1_096 = 115, EX1_097 = 116, EX1_105 = 117, EX1_110 = 118, EX1_116 = 119,
            EX1_124 = 120, EX1_128 = 121, EX1_129 = 122, EX1_130 = 123, EX1_131 = 124, EX1_133 = 125, EX1_134 = 126,
            EX1_136 = 127, EX1_144 = 128, EX1_145 = 129, EX1_154 = 130, EX1_160 = 131, EX1_162 = 132, EX1_164 = 133,
            EX1_165 = 134, EX1_166 = 135, EX1_169 = 136, EX1_173 = 137, EX1_178 = 138, EX1_238 = 139, EX1_241 = 140,
            EX1_245 = 141, EX1_246 = 142, EX1_247 = 143, EX1_248 = 144, EX1_249 = 145, EX1_250 = 146, EX1_258 = 147,
            EX1_259 = 148, EX1_274 = 149, EX1_275 = 150, EX1_277 = 151, EX1_278 = 152, EX1_279 = 153, EX1_284 = 154,
            EX1_287 = 155, EX1_289 = 156, EX1_294 = 157, EX1_295 = 158, EX1_298 = 159, EX1_302 = 160, EX1_303 = 161,
            EX1_308 = 162, EX1_309 = 163, EX1_310 = 164, EX1_316 = 165, EX1_319 = 166, EX1_323 = 167, EX1_332 = 168,
            EX1_334 = 169, EX1_335 = 170, EX1_339 = 171, EX1_341 = 172, EX1_349 = 173, EX1_350 = 174, EX1_354 = 175,
            EX1_355 = 176, EX1_362 = 177, EX1_363 = 178, EX1_366 = 179, EX1_371 = 180, EX1_382 = 181, EX1_383 = 182,
            EX1_384 = 183, EX1_391 = 184, EX1_392 = 185, EX1_393 = 186, EX1_396 = 187, EX1_398 = 188, EX1_399 = 189,
            EX1_400 = 190, EX1_402 = 191, EX1_405 = 192, EX1_407 = 193, EX1_408 = 194, EX1_409 = 195, EX1_410 = 196,
            EX1_411 = 197, EX1_412 = 198, EX1_414 = 199, EX1_531 = 200, EX1_533 = 201, EX1_534 = 202, EX1_536 = 203,
            EX1_537 = 204, EX1_538 = 205, EX1_539 = 206, EX1_543 = 207, EX1_544 = 208, EX1_554 = 209, EX1_556 = 210,
            EX1_557 = 211, EX1_558 = 212, EX1_559 = 213, EX1_561 = 214, EX1_563 = 215, EX1_564 = 216, EX1_565 = 217,
            EX1_567 = 218, EX1_571 = 219, EX1_572 = 220, EX1_573 = 221, EX1_575 = 222, EX1_581 = 223, EX1_590 = 224,
            EX1_591 = 225, EX1_593 = 226, EX1_594 = 227, EX1_603 = 228, EX1_604 = 229, EX1_606 = 230, EX1_607 = 231,
            EX1_608 = 232, EX1_609 = 233, EX1_610 = 234, EX1_611 = 235, EX1_612 = 236, EX1_613 = 237, EX1_617 = 238,
            EX1_619 = 239, EX1_620 = 240, EX1_621 = 241, EX1_622 = 242, EX1_623 = 243, EX1_624 = 244, EX1_625 = 245,
            NEW1_007 = 246, NEW1_008 = 247, NEW1_010 = 248, NEW1_011 = 249, NEW1_012 = 250, NEW1_018 = 251,
            NEW1_019 = 252, NEW1_020 = 253, NEW1_021 = 254, NEW1_022 = 255, NEW1_023 = 256, NEW1_026 = 257,
            NEW1_030 = 258, NEW1_031 = 259, NEW1_036 = 260, NEW1_041 = 261, CS2_013t = 262, CS2_050 = 263,
            CS2_051 = 264, CS2_052 = 265, NEW1_009 = 266, CS2_082 = 267, CS2_101t = 268, CS2_boar = 269,
            CS2_mirror = 270, CS2_tk1 = 271, hexfrog = 272, skele21 = 273, DREAM_01 = 274, DREAM_02 = 275,
            DREAM_03 = 276, DREAM_04 = 277, DREAM_05 = 278, EX1_014t = 279, EX1_110t = 280, EX1_116t = 281,
            EX1_130a = 282, EX1_131t = 283, EX1_158t = 284, EX1_160t = 285, EX1_165t1 = 286, EX1_165t2 = 287,
            EX1_323w = 288, EX1_383t = 289, EX1_398t = 290, EX1_409t = 291, EX1_534t = 292, EX1_538t = 293,
            EX1_554t = 294, EX1_573t = 295, EX1_tk11 = 296, EX1_tk9 = 297, EX1_tk34 = 298, GAME_005 = 299,
            NEW1_026t = 300, NEW1_032 = 301, NEW1_033 = 302, NEW1_034 = 303,
            CS2_007 = 304, CS2_008 = 305, EX1_155 = 306, EX1_158 = 307, EX1_161 = 308, EX1_570 = 309,
            EX1_578 = 310, EX1_549 = 311, CS2_025 = 312, tt_010 = 313, EX1_132 = 314, EX1_360 = 315, EX1_365 = 316,
            EX1_379 = 317, CS2_003 = 318, EX1_345 = 319, EX1_626 = 320, CS2_077 = 321, EX1_126 = 322,
            EX1_137 = 323, EX1_522 = 324, NEW1_004 = 325, NEW1_005 = 326, NEW1_014 = 327, CS2_037 = 328,
            CS2_038 = 329, CS2_039 = 330, CS2_041 = 331, CS2_053 = 332, EX1_243 = 333, EX1_244 = 334,
            EX1_251 = 335, EX1_587 = 336, CS2_059 = 337, CS2_061 = 338, CS2_063 = 339, EX1_301 = 340,
            EX1_304 = 341, EX1_306 = 342, EX1_312 = 343, EX1_313 = 344, EX1_315 = 345, EX1_317 = 346,
            EX1_320 = 347, EX1_596 = 348, NEW1_003 = 349, CS2_103 = 350, CS2_104 = 351, CS1_042 = 352,
            CS1_069 = 353, CS2_118 = 354, CS2_121 = 355, CS2_122 = 356, CS2_127 = 357, CS2_131 = 358,
            CS2_141 = 359, CS2_150 = 360, CS2_151 = 361, CS2_155 = 362, CS2_161 = 363, CS2_162 = 364,
            CS2_168 = 365, CS2_169 = 366, CS2_172 = 367, CS2_186 = 368, CS2_187 = 369, CS2_189 = 370,
            CS2_201 = 371, CS2_213 = 372, CS2_226 = 373, CS2_231 = 374, DS1_055 = 375, EX1_001 = 376,
            EX1_006 = 377, EX1_009 = 378, EX1_011 = 379, EX1_021 = 380, EX1_025 = 381, EX1_033 = 382,
            EX1_044 = 383, EX1_057 = 384, EX1_059 = 385, EX1_062 = 386, EX1_076 = 387, EX1_082 = 388,
            EX1_083 = 389, EX1_085 = 390, EX1_100 = 391, EX1_102 = 392, EX1_103 = 393, EX1_112 = 394,
            EX1_170 = 395, EX1_283 = 396, EX1_390 = 397, EX1_506 = 398, EX1_507 = 399, EX1_508 = 400,
            EX1_509 = 401, EX1_560 = 402, EX1_562 = 403, EX1_577 = 404, EX1_582 = 405, EX1_583 = 406,
            EX1_584 = 407, EX1_586 = 408, EX1_595 = 409, EX1_597 = 410, EX1_614 = 411, EX1_616 = 412,
            NEW1_016 = 413, NEW1_017 = 414, NEW1_024 = 415, NEW1_025 = 416, NEW1_027 = 417, NEW1_029 = 418,
            NEW1_037 = 419, NEW1_038 = 420, NEW1_040 = 421, PRO_001 = 422, tt_004 = 423, EX1_tk28 = 424,
            EX1_tk29 = 425, EX1_finkle = 426, EX1_598 = 427, EX1_506a = 428, CS2_152 = 429, EX1_025t = 430,
            NEW1_040t = 431, EX1_614t = 432, EX1_345t = 433, tt_010a = 434, Mekka1 = 435, Mekka2 = 436,
            Mekka3 = 437, Mekka4 = 438, Mekka4t = 439, PRO_001a = 440, PRO_001b = 441, PRO_001c = 442,
            PRO_001at = 443;

        internal const int NetworkCards = 444;

        // Entries the engine names differently in a Classic match: (engine id, table entry).
        private static readonly string[,] Renamed =
        {
            { "VAN_EX1_tk9", "EX1_158t" },    // Soul of the Forest's Treant
            { "VAN_EX1_tk9b", "EX1_tk9" },    // Force of Nature's Treant: Charge, dies at the end of the turn
            { "VAN_TU4e_002t", "EX1_614t" },  // Illidan's Flame of Azzinoth
        };

        internal static readonly int Count = Ids.Length;
        internal static readonly CardKind[] Kind = new CardKind[Count];
        internal static readonly byte[] Races = new byte[Count], Class = new byte[Count], SpellPower = new byte[Count];
        internal static readonly byte[] Overload = new byte[Count];
        internal static readonly short[] Cost = new short[Count], Attack = new short[Count], Keywords = new short[Count];
        internal static readonly short[] Health = new short[Count];             // durability for a weapon
        internal static readonly bool[] Secret = new bool[Count], ChooseOne = new bool[Count];
        internal static readonly bool[] Collectible = new bool[Count];
        internal static readonly bool[] CantAttack = new bool[Count];           // Ancient Watcher, Ragnaros
        internal static readonly bool[] Elusive = new bool[Count];              // no target of spells or Hero Powers
        internal static readonly bool[] CaresForPosition = new bool[Count];     // acts on its neighbours
        internal static readonly bool[] Poisonous = new bool[Count];            // destroys what it damages
        private static readonly string[] names = new string[Count];
        private static readonly Dictionary<string, short> index = new Dictionary<string, short>(StringComparer.Ordinal);
        internal const byte Beast = (byte)SabberStoneCore.Enums.Race.BEAST, Demon = (byte)SabberStoneCore.Enums.Race.DEMON;
        internal const byte Murloc = (byte)SabberStoneCore.Enums.Race.MURLOC, Pirate = (byte)SabberStoneCore.Enums.Race.PIRATE;
        internal const byte Totem = (byte)SabberStoneCore.Enums.Race.TOTEM;

        static ClassicCards()
        {
            for (short i = 0; i < Count; i++)
            {
                string id = Ids[i], engineId = "VAN_" + id;
                for (int k = 0; k < Renamed.GetLength(0); k++)
                    if (Renamed[k, 1] == id) engineId = Renamed[k, 0];
                if (!Cards.TryFromId(engineId, out var card))
                {
                    // Only tokens may lack a Classic printing. A missing collectible means the catalog is not loaded.
                    if (!Cards.TryFromId(id, out card) || card.Collectible)
                        throw new InvalidOperationException("The Classic AI needs the Classic card catalog: " + engineId);
                }
                // The plain id stays known too: some effects of a Classic match create the unprefixed token.
                if (!index.ContainsKey(id)) index[id] = i;
                index[engineId] = i;
                Read(i, card);
            }
            CantAttack[EX1_045] = CantAttack[EX1_298] = true;
            Elusive[NEW1_023] = Elusive[DREAM_01] = true;
            CaresForPosition[EX1_162] = CaresForPosition[EX1_565] = true;
            CaresForPosition[EX1_058] = CaresForPosition[EX1_093] = true;
            CaresForPosition[EX1_304] = CaresForPosition[EX1_584] = true;
            Poisonous[EX1_170] = Poisonous[EX1_522] = true;
        }

        private static void Read(int i, Card card)
        {
            names[i] = card.Name;
            Kind[i] = card.Type == CardType.MINION ? CardKind.Minion
                : card.Type == CardType.WEAPON ? CardKind.Weapon : CardKind.Spell;
            Cost[i] = (short)card.Cost;
            Attack[i] = (short)card.ATK;
            Health[i] = (short)(Kind[i] == CardKind.Weapon ? card[GameTag.DURABILITY] : card.Health);
            Races[i] = (byte)card[GameTag.CARDRACE];
            if (card.IsRace(SabberStoneCore.Enums.Race.BEAST)) Races[i] = Beast;     // the Homing Chicken too
            Class[i] = (byte)card.Class;
            SpellPower[i] = (byte)card.SpellPower;
            Overload[i] = (byte)card.Overload;
            Secret[i] = card.IsSecret;
            ChooseOne[i] = card.ChooseOne;
            Collectible[i] = card.Collectible;
            int keywords = 0;
            if (card[GameTag.TAUNT] == 1) keywords |= Flag.Taunt;
            if (card[GameTag.DIVINE_SHIELD] == 1) keywords |= Flag.DivineShield;
            if (card[GameTag.STEALTH] == 1) keywords |= Flag.Stealth;
            if (card[GameTag.CHARGE] == 1) keywords |= Flag.Charge;
            if (card[GameTag.WINDFURY] == 1) keywords |= Flag.Windfury;
            Keywords[i] = (short)keywords;
        }

        // The entry for an engine card id (VAN_ or plain); false when the simulator has no rules for that card.
        internal static bool TryIndex(string id, out short entry)
        {
            entry = -1;
            return id != null && index.TryGetValue(id, out entry);
        }

        internal static string Name(int entry) => entry < 0 ? "?" : names[entry];

        // Runs the static constructor, so a missing catalog is reported when the AI is created, not in mid-match.
        internal static void Load() { }
    }

    // Hero Powers, in the order the network knows them.
    internal static class HeroPowers
    {
        internal const int Heal = 0, Shapeshift = 1, Fireblast = 2, Totem = 3, LifeTap = 4, Dagger = 5, Recruit = 6;
        internal const int Armor = 7, SteadyShot = 8, Inferno = 9, MindSpike = 10, MindShatter = 11;

        private static readonly string[] Ids =
        {
            "CS1h_001", "CS2_017", "CS2_034", "CS2_049", "CS2_056", "CS2_083b", "CS2_101", "CS2_102", "DS1h_292",
            "EX1_tk33", "EX1_625t", "EX1_625t2",
        };

        // The Classic printings of the nine class powers, in the same order.
        private static readonly string[] Classic =
        {
            "VAN_HERO_09bp", "VAN_HERO_06bp", "VAN_HERO_08bp", "VAN_HERO_02bp", "VAN_HERO_07bp", "VAN_HERO_03bp",
            "VAN_HERO_04bp", "VAN_HERO_01bp", "VAN_HERO_05bp",
        };

        // -1 for a Hero Power the simulator does not know.
        internal static int Of(string id)
        {
            if (id == null) return -1;
            int at = Array.IndexOf(Classic, id);
            if (at >= 0) return at;
            if (id.StartsWith("VAN_", StringComparison.Ordinal)) id = id.Substring(4);
            return Array.IndexOf(Ids, id);
        }

        internal static int OfClass(CardClass cardClass)
        {
            switch (cardClass)
            {
                case CardClass.PRIEST: return Heal;
                case CardClass.DRUID: return Shapeshift;
                case CardClass.MAGE: return Fireblast;
                case CardClass.SHAMAN: return Totem;
                case CardClass.WARLOCK: return LifeTap;
                case CardClass.ROGUE: return Dagger;
                case CardClass.PALADIN: return Recruit;
                case CardClass.WARRIOR: return Armor;
                default: return SteadyShot;
            }
        }
    }
}
