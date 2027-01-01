using System.Collections.Generic;
using System.Linq;

namespace SabberStoneCore.Model
{
    public sealed partial class HistoryFacts
    {
        // Rewrites entity IDs in place after canonical compaction so removed private payloads cannot shift public history IDs.
        internal HistoryFacts RemapEntityIds(IReadOnlyDictionary<int, int> ids, ISet<int> removed)
        {
            int Map(int id) => id == 0 ? 0 : ids.TryGetValue(id, out int mapped) ? mapped : removed.Contains(id) ? 0 : id;
            var result = new HistoryFacts
            {
                NextOperation = NextOperation,
                NextCast = NextCast,
                NextIncarnation = NextIncarnation,
                CurrentTurn = CurrentTurn,
                _initialFrozen = _initialFrozen,
                _projected = _projected,
                _residencesGuessed = _residencesGuessed,
                _projectionOwner = _projectionOwner,
                _consumers = _consumers,
                _definitions = _definitions,
                _futureTurnOperations = new List<long>(_futureTurnOperations),
                _currentExtraTurnOperations = new List<long>(_currentExtraTurnOperations),
                _startedTurnOperation = _startedTurnOperation,
                _evidenceFailure = _evidenceFailure,
                _initial = _initial.Where(p => !removed.Contains(p.Key))
                    .ToDictionary(p => Map(p.Key), p => p.Value),
                _unavailableOrigins = new HashSet<int>(_unavailableOrigins.Where(id => !removed.Contains(id)).Select(Map)),
                _board = _board.Where(p => !removed.Contains(p.Key))
                    .ToDictionary(p => Map(p.Key), p => p.Value),
            };
            foreach (var f in Records)
            {
                HistoryFact mapped = f switch
                {
                    CardPlayedFact c => new CardPlayedFact(c, Map(c.EntityId)),
                    SpellCastFact c => new SpellCastFact(c, Map(c.EntityId)),
                    MinionSummonedFact c => new MinionSummonedFact(c, Map(c.EntityId)),
                    MinionDiedFact c => new MinionDiedFact(c, Map(c.EntityId), Map(c.SourceId)),
                    CardDiscardedFact c => new CardDiscardedFact(c, Map(c.EntityId)),
                    MinionRebornFact c => new MinionRebornFact(c, Map(c.EntityId), Map(c.ReturnedEntityId)),
                    MinionAwakenedFact c => new MinionAwakenedFact(c, Map(c.EntityId), Map(c.SourceId)),
                    CardTransferredFact c => new CardTransferredFact(c, Map(c.EntityId), Map(c.SourceId)),
                    HandEnteredFact h => new HandEnteredFact(h.Sequence, h.Turn, h.ControllerId, h.ActiveControllerId,
                        Map(h.EntityId), h.EntryKind, Map(h.SourceId), h.FromZone),
                    ShuffleOperationFact s => new ShuffleOperationFact(s.Sequence, s.Turn, s.ControllerId, s.ActiveControllerId,
                        s.OperationId, Map(s.EntityId), s.DestinationControllerId, s.IsFirst),
                    DiscoverCompletedFact d => new DiscoverCompletedFact(d.Sequence, d.Turn, d.ControllerId, d.ActiveControllerId,
                        d.OperationId, d.SelectionIds.Select(Map), d.DefinitionsKnown ? d.SelectedDefinitions.ToArray() : null, d.KeepAll),
                    ControlChangedFact c => new ControlChangedFact(c.Sequence, c.Turn, c.ControllerId, c.ActiveControllerId,
                        Map(c.EntityId), c.FromIncarnation, c.ToIncarnation, c.FromControllerId, c.ToControllerId,
                        Map(c.SourceId), c.SourceControllerId, c.CastId, c.ResolutionId),
                    CardBurnedFact c => new CardBurnedFact(c.Sequence, c.Turn, c.ControllerId, c.ActiveControllerId,
                        Map(c.CardId), Map(c.SourceId), c.SourceControllerId, c.CastId, c.ResolutionId, c.Reason),
                    KeywordAppliedFact k => new KeywordAppliedFact(k.Sequence, k.Turn, k.ControllerId, k.ActiveControllerId,
                        Map(k.TargetId), Map(k.SourceId), k.SourceControllerId, k.CastId, k.ResolutionId, k.Keyword, k.ChangedFromFalse),
                    CorpseSpentFact c => new CorpseSpentFact(c.Sequence, c.Turn, c.ControllerId, c.ActiveControllerId,
                        c.Amount, Map(c.SourceId), c.SourceControllerId, c.CastId, c.ResolutionId),
                    DeathrattleResolvedFact d => new DeathrattleResolvedFact(d.Sequence, d.Turn, d.ControllerId, d.ActiveControllerId,
                        Map(d.EntityId), d.Incarnation, Map(d.EffectSourceId), d.ResolutionId),
                    SpellCounteredFact s => new SpellCounteredFact(s.Sequence, s.Turn, s.ControllerId, s.ActiveControllerId,
                        Map(s.SpellEntityId), s.BaseCost, s.CasterControllerId, Map(s.CounterSourceId), s.CounterControllerId, s.CastId, s.ResolutionId),
                    ExtraTurnGrantedFact e => new ExtraTurnGrantedFact(e.Sequence, e.Turn, e.ControllerId, e.ActiveControllerId,
                        e.OperationId, Map(e.SourceId), e.SourceControllerId, e.CastId, e.ResolutionId),
                    ExtraTurnStartedFact e => new ExtraTurnStartedFact(e.Sequence, e.Turn, e.ControllerId, e.ActiveControllerId,
                        e.OperationId, Map(e.GrantSourceId), e.GrantResolutionId),
                    ComboActivatedFact c => new ComboActivatedFact(c.Sequence, c.Turn, c.ControllerId, c.ActiveControllerId,
                        Map(c.CardEntityId), c.PlayId, c.ResolutionId),
                    MaxManaChangedFact m => new MaxManaChangedFact(m.Sequence, m.Turn, m.ControllerId, m.ActiveControllerId,
                        m.OldMaximum, m.NewMaximum, m.Temporary, Map(m.SourceId), m.SourceControllerId, m.ResolutionId),
                    HeroFatalFact h => new HeroFatalFact(h.Sequence, h.Turn, h.ControllerId, h.ActiveControllerId,
                        Map(h.HeroId), Map(h.SourceId), h.SourceControllerId, h.Cause, h.CastId, h.ResolutionId, h.FatalDamageSequence),
                    SpellBodyStartedFact s => new SpellBodyStartedFact(s.Sequence, s.Turn, s.ControllerId, s.ActiveControllerId,
                        s.CastId, Map(s.SpellEntityId), s.ResolutionId),
                    MinionLeftPlayFact m => new MinionLeftPlayFact(m.Sequence, m.Turn, m.ControllerId, m.ActiveControllerId,
                        Map(m.EntityId), m.Incarnation, Map(m.SourceId), m.SourceControllerId, m.CastId, m.ResolutionId, m.Reason),
                    MinionFormChangedFact m => new MinionFormChangedFact(m.Sequence, m.Turn, m.ControllerId, m.ActiveControllerId,
                        Map(m.OldEntityId), m.OldIncarnation, m.OldDefinition, Map(m.NewEntityId), m.NewIncarnation, m.NewDefinition,
                        Map(m.SourceId), m.SourceControllerId, m.CastId, m.ResolutionId),
                    PlayerActionFact p => new PlayerActionFact(p.Sequence, p.Turn, p.ControllerId, p.ActiveControllerId,
                        p.Kind, Map(p.SourceId), Map(p.TargetId), p.RelatedPlayId),
                    CombatStartedFact c => new CombatStartedFact(c.Sequence, c.Turn, c.ControllerId, c.ActiveControllerId,
                        c.AttackId, Map(c.AttackerId), c.AttackerType, Map(c.TargetId), c.TargetControllerId, c.TargetType,
                        c.AttackDamage, c.AttackerIncarnation, c.AttackerDefinition, c.TargetPreHitHealth, c.TargetPreHitArmor, c.ResolutionId),
                    DamageResolvedHistoryFact d => new DamageResolvedHistoryFact(d.Sequence, d.Turn, d.ControllerId, d.ActiveControllerId,
                        Map(d.SourceId), d.SourceKind, d.CastId, d.AttackId, d.ResolutionId, d.Cause,
                        Map(d.VictimId), d.VictimControllerId, d.VictimType, d.ArmorDamage, d.HealthDamage, d.PreHitHealth),
                    HeroHealthChangedFact h => new HeroHealthChangedFact(h.Sequence, h.Turn, h.ControllerId, h.ActiveControllerId,
                        Map(h.HeroId), h.OldHealth, h.NewHealth, h.Reason),
                    ArmorGainedFact a => new ArmorGainedFact(a.Sequence, a.Turn, a.ControllerId, a.ActiveControllerId,
                        Map(a.EntityId), a.Amount),
                    AttackStartedFact a => new AttackStartedFact(a.Sequence, a.Turn, a.ControllerId, a.ActiveControllerId,
                        Map(a.AttackerId), a.AttackerType, Map(a.TargetId), a.TargetControllerId, a.TargetType, a.Origin,
                        a.AttackDamage, a.AttackerIncarnation, a.AttackerDefinition, a.TargetPreHitHealth, a.TargetPreHitArmor, a.ResolutionId),
                    AttackFinishedFact a => new AttackFinishedFact(a.Sequence, a.Turn, a.ControllerId, a.ActiveControllerId,
                        a.AttackId, Map(a.AttackerId), a.AttackerType, Map(a.TargetId), a.TargetControllerId, a.TargetType, a.Origin, a.ReachedCombat),
                    ManaSpentFact m => new ManaSpentFact(m.Sequence, m.Turn, m.ControllerId, m.ActiveControllerId,
                        Map(m.EntityId), m.Mana, m.Health, m.ActionKind, m.RelatedPlayId, m.SpentLastMana),
                    ResidenceChangedFact r => new ResidenceChangedFact(r.Sequence, r.Turn, r.ControllerId, r.ActiveControllerId,
                        Map(r.EntityId), r.Zone, r.Entered),
                    StarshipLaunchedFact l => new StarshipLaunchedFact(l.Sequence, l.Turn, l.ControllerId, l.ActiveControllerId,
                        Map(l.StarshipEntityId), l.StarshipDefinition, l.LaunchCost, l.Free, l.PieceCardIds),
                    _ => f,
                };
                result.Append(mapped);
            }
            return result;
        }
    }
}
