using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Points.Views;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users.Events;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Infrastructure.Security;

namespace RngHelpdesk.Infrastructure.Points;

public sealed class PointHistoryProjection :
    IProjectionState,
    IRankDependentProjection,
    IProjectionHandler<UserCreatedEvent>,
    IProjectionHandler<ClanPointsChangedEvent>,
    IProjectionHandler<UserAppRoleChangedEvent>,
    IPointHistoryReadStore
{
    private sealed class UserPointState
    {
        public int TotalPoints;
        public AppRole AppRole = AppRole.Member;
        public List<PointHistoryItem> History = new();

        // What each History entry's ranks were derived from, so they can be derived again.
        public List<RankInputs> Inputs = new();
    }

    private readonly record struct RankInputs(AppRole RoleBefore, int PointsBefore, AppRole RoleAfter, int PointsAfter, bool IsPointChange = false);

    private readonly Dictionary<ulong, UserPointState> _store = new();
    private readonly RankResolver _rankResolver;
    private readonly object _lock = new();

    public bool IsEmpty
    {
        get { lock (_lock) { return _store.Count == 0; } }
    }

    public PointHistoryProjection(RankResolver rankResolver)
    {
        _rankResolver = rankResolver;
    }

    public Task<IReadOnlyList<PointHistoryItem>> GetPointHistoryForUserAsync(ulong userId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<PointHistoryItem>>(_store.TryGetValue(userId, out var state)
                ? state.History.ToList()
                : Array.Empty<PointHistoryItem>());
        }
    }

    public Task<IReadOnlyList<RecentPointChange>> GetRecentPointChangesAsync(int take, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var changes = new List<RecentPointChange>();
            foreach (var (userId, state) in _store)
                for (var i = 0; i < state.History.Count; i++)
                    if (state.Inputs[i].IsPointChange)
                        changes.Add(new RecentPointChange(userId, state.History[i]));

            return Task.FromResult<IReadOnlyList<RecentPointChange>>(
                changes.OrderByDescending(c => c.Item.OccurredAt).Take(take).ToList());
        }
    }

    public Task<int> GetCountForUserAsync(ulong userId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_store.TryGetValue(userId, out var state)
                ? state.History.Count
                : 0);
        }
    }

    private RankRef? GetDisplayedRank(UserPointState state)
    {
        return _rankResolver.Resolve(state.AppRole, state.TotalPoints);
    }

    public void RecomputeRanks()
    {
        lock (_lock)
        {
            foreach (var state in _store.Values)
            {
                for (var i = 0; i < state.History.Count; i++)
                {
                    var item = state.History[i];
                    var inputs = state.Inputs[i];

                    state.History[i] = new PointHistoryItem
                    {
                        Delta = item.Delta,
                        Reason = item.Reason,
                        OccurredAt = item.OccurredAt,
                        RankBefore = item.RankBefore is null ? null : _rankResolver.Resolve(inputs.RoleBefore, inputs.PointsBefore),
                        RankAfter = _rankResolver.Resolve(inputs.RoleAfter, inputs.PointsAfter)
                    };
                }
            }
        }
    }

    #region Projections

    public void Project(UserCreatedEvent e)
    {
        lock (_lock)
        {
            if (_store.ContainsKey(e.UserId))
                return;

            var initialRole = AppRole.Member;
            var initialRank = _rankResolver.Resolve(initialRole, 0);

            _store[e.UserId] = new UserPointState
            {
                TotalPoints = 0,
                AppRole = initialRole,
                History =
                {
                    new PointHistoryItem
                    {
                        Delta = 0,
                        Reason = "Account created",
                        OccurredAt = e.OccurredAt,
                        RankBefore = null,
                        RankAfter = initialRank
                    }
                },
                Inputs = { new RankInputs(initialRole, 0, initialRole, 0) }
            };
        }
    }

    public void Project(UserAppRoleChangedEvent e)
    {
        lock (_lock)
        {
            if (!_store.TryGetValue(e.UserId, out var state))
                return;

            var rankBefore = GetDisplayedRank(state);
            var roleBefore = state.AppRole;

            state.AppRole = e.NewRole;

            var rankAfter = GetDisplayedRank(state);

            state.History.Add(new PointHistoryItem
            {
                Delta = 0,
                Reason = $"Authority role changed: {e.OldRole} → {e.NewRole}",
                OccurredAt = e.OccurredAt,
                RankBefore = rankBefore,
                RankAfter = rankAfter
            });
            state.Inputs.Add(new RankInputs(roleBefore, state.TotalPoints, state.AppRole, state.TotalPoints));
        }
    }

    public void Project(ClanPointsChangedEvent e)
    {
        lock (_lock)
        {
            if (!_store.TryGetValue(e.UserId, out var state))
                return;

            var rankBefore = GetDisplayedRank(state);
            var pointsBefore = state.TotalPoints;

            state.TotalPoints += e.Delta;

            var rankAfter = GetDisplayedRank(state);

            state.History.Add(new PointHistoryItem
            {
                Delta = e.Delta,
                Reason = e.Reason,
                OccurredAt = e.OccurredAt,
                RankBefore = rankBefore,
                RankAfter = rankAfter
            });
            state.Inputs.Add(new RankInputs(state.AppRole, pointsBefore, state.AppRole, state.TotalPoints, true));
        }
    }

    #endregion
}