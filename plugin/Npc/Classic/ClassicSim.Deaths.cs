using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // Deaths, Deathrattles and the end of the game.
    internal sealed partial class ClassicSim
    {
        private readonly Minion[] dead = new Minion[16];
        private readonly int[] deadSide = new int[16], deadSlot = new int[16];
        private int takenGhoul;              // entity id of a Flesheating Ghoul already stolen in this wave

        // ---- deaths ----------------------------------------------------------------------------------------------------
        // Deaths and their Deathrattles until nothing more dies; then the game-over check.
        private void Settle()
        {
            Flush();
            UpdateAuras();
            while (true)
            {
                int n = RemoveDead();
                if (n == 0) break;
                takenGhoul = 0;
                // In order of play.
                for (int i = 1; i < n; i++)
                    for (int j = i; j > 0 && dead[j].Order < dead[j - 1].Order; j--)
                    {
                        var m = dead[j]; dead[j] = dead[j - 1]; dead[j - 1] = m;
                        int z = deadSide[j]; deadSide[j] = deadSide[j - 1]; deadSide[j - 1] = z;
                        z = deadSlot[j]; deadSlot[j] = deadSlot[j - 1]; deadSlot[j - 1] = z;
                    }
                UpdateAuras();
                for (int i = 0; i < n; i++)
                    if (Races[dead[i].Card] == Beast) FeedHyenas(deadSide[i]);
                // No effect below runs Settle again, so the list stays as it is.
                // Cult Master and Flesheating Ghoul; a minion Redemption brings back was not there to see it.
                for (int i = 0; i < n; i++)
                {
                    int s = deadSide[i];
                    for (int k = CountText(s, EX1_595); k > 0; k--) Draw(s);
                    for (int q = 0; q < 2; q++)
                        for (int j = 0; j < P[q].BoardCount; j++)
                            if (P[q].Board[j].Card == tt_004 && P[q].Board[j].Text) P[q].Board[j].Attack++;
                }
                // Redemption answers a death before any Deathrattle runs.
                for (int i = 0; i < n; i++)
                {
                    int s = deadSide[i];
                    if (s != Current && P[s].SecretCount > 0 && P[s].BoardCount < 7 && HasSecret(s, EX1_136)
                        && TakeSecret(s, EX1_136))                                              // Redemption
                    {
                        int back = Summon(s, dead[i].Card);
                        if (back >= 0) P[s].Board[back].Health = 1;
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    int s = deadSide[i];
                    if (dead[i].Text) Deathrattle(s, dead[i].Card, deadSlot[i], i);
                    // What Soul of the Forest and Ancestral Spirit added.
                    for (int k = dead[i].Treants; k > 0; k--) Summon(s, EX1_158t);
                    for (int k = dead[i].Ancestral; k > 0; k--) Summon(s, dead[i].Card, deadSlot[i]);
                }
                Flush();
                UpdateAuras();
            }
            bool a = P[0].Hp <= 0, b = P[1].Hp <= 0;
            if (a || b) Winner = a && b ? 2 : a ? 1 : 0;
        }

        private int RemoveDead()
        {
            int n = 0;
            for (int s = 0; s < 2; s++)
            {
                var x = P[s];
                int keep = 0;
                for (int i = 0; i < x.BoardCount; i++)
                {
                    if (x.Board[i].Health <= 0 || x.Board[i].Has(Flag.Dead))
                    {
                        dead[n] = x.Board[i]; deadSlot[n] = i; deadSide[n++] = s;
                    }
                    else
                    {
                        if (keep != i) x.Board[keep] = x.Board[i];
                        keep++;
                    }
                }
                x.BoardCount = keep;
                if (x.WeaponCard >= 0 && x.WeaponDurability <= 0) BreakWeapon(s);
            }
            return n;
        }

        private void FeedHyenas(int s)
        {
            var x = P[s];
            for (int k = 0; k < x.BoardCount; k++)
                if (x.Board[k].Card == EX1_531 && x.Board[k].Text)
                {
                    x.Board[k].Attack += 2; x.Board[k].Health++; x.Board[k].MaxHealth++;
                }
        }

        // before: the deaths of this wave that came ahead of this one, in order of play.
        private void Deathrattle(int s, int card, int slot, int before)
        {
            int e = 1 - s;
            switch (card)
            {
                case EX1_012: case EX1_096: Draw(s); break;
                case EX1_029: HitNow(e * 8 + Hero, 2); break;
                case EX1_097: DamageAllBut(None, 2); break;
                case EX1_110: Summon(s, EX1_110t, slot); break;
                case EX1_383: Equip(s, EX1_383t); break;
                case EX1_534: Summon(s, EX1_534t, slot); Summon(s, EX1_534t, slot + 1); break;
                case EX1_556: Summon(s, skele21, slot); break;
                case EX1_577: Summon(e, EX1_finkle); break;
                case EX1_016:
                    int k = RandomMinion(e, -1, true);
                    if (k < 0 || P[s].BoardCount >= 7) break;
                    Steal(e, k, s);
                    // In the engine a stolen Flesheating Ghoul has not yet counted the deaths ahead of Sylvanas, and
                    // never does.
                    ref Minion taken = ref P[s].Board[P[s].BoardCount - 1];
                    // Stolen a second time in the same wave, it loses nothing more.
                    if (taken.Card == tt_004 && taken.Text && taken.Id != takenGhoul)
                    {
                        taken.Attack -= (short)before;
                        takenGhoul = taken.Id;
                    }
                    break;
            }
        }
    }
}
