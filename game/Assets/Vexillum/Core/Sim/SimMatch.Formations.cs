using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Formazioni dell'IA (dicembre 2026). Prima l'IA lasciava ogni reggimento in linea (GDD 6.5): le formazioni erano solo del giocatore.
    /// Ora, a Media e Difficile (Facile resta com'era) e solo nelle partite complete, ogni reggimento sceglie la formazione in base a ciò che l'IA
    /// ha avvistato (<c>_visibleEnemies</c>, mai dati nascosti):
    /// - quadrato: fanteria e picchieri con cavalleria nemica vicina;
    /// - ordine sparso: tiratori con tiratori nemici vicini e nessuna mischia nemica addosso;
    /// - cuneo: cavalleria pesante in marcia verso un reggimento nemico a portata di carica;
    /// - colonna di marcia: in marcia lontano dal nemico (più veloce); al contatto torna in linea;
    /// - altrimenti linea.
    /// Un reggimento non cambia formazione prima di <see cref="GameRules.AiFormationDwell"/> secondi dall'ultimo cambio. Tutto è deterministico:
    /// solo distanze e confronti, nessun sorteggio. <c>SimSettings.NoForm</c> ripristina l'IA di prima, per le misure A/B (<c>levels --noform</c>).
    /// </summary>
    public sealed partial class SimMatch
    {
        bool AiUsesFormations(int t)
        {
            return !Settings.BattleMode && !Settings.NoForm(t) && Settings.LevelOf(t) != AiLevel.Facile;
        }

        void AIFormations(int t, List<SimRegiment> own, List<SimRegiment> enemies)
        {
            if (!AiUsesFormations(t)) return;
            foreach (var r in own)
            {
                if (r.Alive <= 0 || r.Forming || r.Class == UnitClass.Esploratore) continue;
                if (Time - r.FormChangedAt < GameRules.AiFormationDwell) continue;
                var want = ChooseFormation(r, enemies);
                if (want == r.Kind) continue;
                SetFormation(r, want);
                r.FormChangedAt = Time;
            }
        }

        FormationKind ChooseFormation(SimRegiment r, List<SimRegiment> enemies)
        {
            float dCav = float.MaxValue, dRanged = float.MaxValue, dMelee = float.MaxValue, dAny = float.MaxValue;
            foreach (var e in enemies)
            {
                if (e.Alive <= 0 || e.Class == UnitClass.Esploratore) continue;
                float d = Vec2.Distance(e.Centroid, r.Centroid);
                if (d < dAny) dAny = d;
                if (e.St.IsCavalry && d < dCav) dCav = d;
                if (e.St.IsRanged) { if (d < dRanged) dRanged = d; }
                else if (d < dMelee) dMelee = d;
            }

            if (GameRules.AiUseSquare && GameRules.FormationAllowed(r.Class, r.Archetype, FormationKind.Quadrato)
                && dCav < (r.Kind == FormationKind.Quadrato ? GameRules.AiSquareCavalryOut : GameRules.AiSquareCavalryIn))
                return FormationKind.Quadrato;

            if (GameRules.FormationAllowed(r.Class, r.Archetype, FormationKind.Sparso)
                && dRanged < GameRules.AiLooseRangedIn && dMelee > GameRules.AiLooseMeleeClear)
                return FormationKind.Sparso;

            if (GameRules.FormationAllowed(r.Class, r.Archetype, FormationKind.Cuneo)
                && r.Order.Active && r.Order.Target != null && r.Order.Target.Alive > 0 && r.Mode != RegimentMode.Combattimento)
            {
                float d = Vec2.Distance(r.Centroid, r.Order.Target.Centroid);
                if (d < GameRules.AiWedgeNear && d > 15f) return FormationKind.Cuneo;
            }

            if (GameRules.AiUseColumn && GameRules.FormationAllowed(r.Class, r.Archetype, FormationKind.Colonna)
                && r.Mode == RegimentMode.Marcia && r.Order.Active
                && Vec2.Distance(r.Centroid, r.Order.Destination) > GameRules.AiColumnMinTravel
                && dAny > (r.Kind == FormationKind.Colonna ? GameRules.AiColumnEnemyIn : GameRules.AiColumnEnemyOut))
                return FormationKind.Colonna;

            return FormationKind.Linea;
        }
    }
}
