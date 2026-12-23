using System;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    public sealed class RecommendationRankingContext
    {
        public enum LocationSource
        {
            PermittedCurrentPosition,
            PreviouslyAuthorizedSnapshot,
#if UNITY_EDITOR
            DevelopmentFixture
#endif
        }

        public Vector2 PlayerPosition { get; }
        public LocationSource Source { get; }
        public string SnapshotSourceId { get; }

        private RecommendationRankingContext(Vector2 position, LocationSource source, string snapshotSourceId = null)
        {
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y))
                throw new ArgumentException("Ranking requires a finite authorized position.", nameof(position));
            PlayerPosition = position;
            Source = source;
            SnapshotSourceId = snapshotSourceId;
        }

        // The requesting caller must establish permission under the applicable study condition.
        public static RecommendationRankingContext FromPermittedCurrentPosition(Vector2 position) =>
            new(position, LocationSource.PermittedCurrentPosition);

        public static RecommendationRankingContext FromAuthorizedSnapshot(KnowledgeContribution contribution)
        {
            if (contribution == null) throw new ArgumentNullException(nameof(contribution));
            return new RecommendationRankingContext(contribution.PlayerLocation, LocationSource.PreviouslyAuthorizedSnapshot,
                contribution.SourceId);
        }

#if UNITY_EDITOR
        public static RecommendationRankingContext FromDevelopmentFixture(Vector2 position) =>
            new(position, LocationSource.DevelopmentFixture);
#endif
    }
}
