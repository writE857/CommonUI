using System;
using UnityEngine;

public sealed partial class PondSpriteLayer
{
    private const float CruiseRest = 1.35f;
    private const float CruiseTurnDuration = 0.5f;
    private const float CruiseTravelDuration = 1.75f;
    private const float CruiseClearance = 4f;
    private const int CruisePathSamples = 8;
    private static readonly float[] CruiseTurnOptions = { 0f, -26f, 26f, -62f, 62f, -115f, 115f, 180f };

    private readonly bool[] _cruiseInitiallyBlocked = new bool[FishPondGame.VisibleFishPoolSize];

    private int _cruiseSlot = -1;
    private int _nextCruiseCandidate;
    private float _cruiseCooldown = CruiseRest;
    private float _cruiseElapsed;
    private float _cruiseStartAngle;
    private float _cruiseHeading;
    private float _cruiseDistance;
    private float _cruiseBend;
    private Vector2 _cruiseOrigin;
    private LineRenderer _cruiseWake;

    internal Func<bool> CanSwim { get; set; }

    internal void PauseFishCruise(float seconds = CruiseRest)
    {
        _cruiseSlot = -1;
        _cruiseCooldown = Mathf.Max(_cruiseCooldown, seconds);
        if (_cruiseWake != null) _cruiseWake.enabled = false;
    }

    private void AdvanceFishCruise(float elapsedSeconds, bool physicsMoved)
    {
        if (elapsedSeconds <= 0f || _fish == null || _pondRect == null) return;

        if (physicsMoved || !_motion.IsSettled || _fishOcclusionDirty || _fishEntryAnimating || CanSwim?.Invoke() == false)
        {
            if (_cruiseSlot >= 0) PauseFishCruise();
            return;
        }

        foreach (PondFishButton button in _fishButtons)
        {
            if (!button.IsHeld) continue;
            if (_cruiseWake != null) _cruiseWake.enabled = false;
            return;
        }

        if (_cruiseSlot < 0)
        {
            _cruiseCooldown -= elapsedSeconds;
            if (_cruiseCooldown > 0f) return;
            if (!TryStartCruise(Unit))
            {
                _cruiseCooldown = 0.7f;
                return;
            }
        }

        int slot = _cruiseSlot;
        _cruiseElapsed += elapsedSeconds;
        float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_cruiseElapsed / CruiseTurnDuration));
        float travel = Mathf.Clamp01((_cruiseElapsed - CruiseTurnDuration) / CruiseTravelDuration);
        float progress = Mathf.SmoothStep(0f, 1f, travel);
        Vector2 position = CruisePosition(progress, out float heading);
        float angle = Mathf.LerpAngle(_cruiseStartAngle, heading, turn);
        _motion.SwimTo(slot, position, angle);
        float unit = Unit;
        PlaceFish(slot, unit);
        UpdateFishOcclusion(unit);

        if (travel >= 1f) PauseFishCruise();
        else if (travel > 0f) DrawCruiseWake(slot, unit, travel);
    }

    private bool TryStartCruise(float unit)
    {
        int visibleCount = 0;
        for (int slot = 0; slot < _fish.Length; slot++)
        {
            if (!IsFishVisible(_fish[slot])) continue;
            _fishBounds[slot] = _fishColliders[slot].bounds;
            visibleCount++;
        }

        for (int offset = 0; offset < _fish.Length; offset++)
        {
            int slot = (_nextCruiseCandidate + offset) % _fish.Length;
            SpriteRenderer fish = _fish[slot];
            if (!IsFishVisible(fish) || !_fishButtons[slot].isActiveAndEnabled ||
                _fishIdBySlot[slot] == _surfacedFishIndex || !PondGrid.IsCatfish(fish.sprite))
                continue;

            Vector2 halfBody = 0.5f * Vector2.Scale(PondGrid.FishContentSize(fish.sprite), _fishVisualBaseScales[slot]);
            float length = halfBody.x * 2f / unit;
            _cruiseOrigin = _motion.Position(slot);
            _cruiseStartAngle = _motion.Rotation(slot);
            for (int other = 0; other < _fish.Length; other++)
            {
                _cruiseInitiallyBlocked[other] = IsFishVisible(_fish[other]) &&
                    _fishColliders[slot].OverlapPoint(_fishBounds[other].center);
            }

            float preferredDistance = Mathf.Min(length * (visibleCount <= 10 ? 0.75f : 0.5f), 112f);
            float turnSide = slot % 2 == 0 ? 1f : -1f;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                _cruiseDistance = preferredDistance * (attempt == 0 ? 1f : 0.55f);
                _cruiseBend = _cruiseDistance * 0.23f * turnSide;
                foreach (float turn in CruiseTurnOptions)
                {
                    _cruiseHeading = _cruiseStartAngle + turn * turnSide;
                    if (!IsCruisePathClear(slot, halfBody, unit)) continue;
                    _cruiseSlot = slot;
                    _nextCruiseCandidate = (slot + 1) % _fish.Length;
                    _cruiseElapsed = 0f;
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsCruisePathClear(int slot, Vector2 halfBody, float unit)
    {
        for (int sample = 0; sample <= CruisePathSamples; sample++)
        {
            float t = sample / (float)CruisePathSamples;
            float turnAngle = Mathf.LerpAngle(_cruiseStartAngle, _cruiseHeading, t);
            if (!IsCruisePoseClear(slot, _cruiseOrigin, turnAngle, halfBody, unit)) return false;

            Vector2 position = CruisePosition(t, out float heading);
            if (!IsCruisePoseClear(slot, position, heading, halfBody, unit)) return false;
        }

        return true;
    }

    private bool IsCruisePoseClear(int slot, Vector2 position, float angle, Vector2 halfBody, float unit)
    {
        Bounds route = CruiseBounds(position, angle, halfBody, unit);
        Vector2 pondHalf = Vector2.Scale(_pondRect.rect.size, _pondRect.lossyScale) * 0.5f;
        Vector2 farCorner = new Vector2(Mathf.Abs(position.x), Mathf.Abs(position.y)) * unit + (Vector2)route.extents;
        Vector2 safeCorner = new Vector2(farCorner.x / pondHalf.x, farCorner.y / pondHalf.y);
        if (safeCorner.sqrMagnitude > 0.88f * 0.88f) return false;

        Vector2 center = route.center;
        float radians = angle * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        Vector2 stride = forward * (halfBody.x * 0.68f);
        Quaternion toStart = Quaternion.Euler(0f, 0f, _cruiseStartAngle - angle);
        Vector2 startCenter = (Vector2)_pondCenter + _cruiseOrigin * unit;
        bool headCovered = false;
        bool tailCovered = false;
        for (int other = 0; other < _fish.Length; other++)
        {
            if (other == slot || !IsFishVisible(_fish[other]) || !OverlapsInPond(route, _fishBounds[other])) continue;

            if (_fish[other].sortingOrder > _fish[slot].sortingOrder)
            {
                PolygonCollider2D collider = _fishColliders[other];
                if (collider.OverlapPoint(center)) return false;
                headCovered |= collider.OverlapPoint(center + stride);
                tailCovered |= collider.OverlapPoint(center - stride);
                if (headCovered && tailCovered) return false;
            }
            else if (!_cruiseInitiallyBlocked[other])
            {
                // Keep the middle of each lower fish available to the player.
                Vector2 offset = (Vector2)_fishBounds[other].center - center;
                if (_fishColliders[slot].OverlapPoint(startCenter + (Vector2)(toStart * offset))) return false;
            }
        }

        return true;
    }

    private Bounds CruiseBounds(Vector2 position, float angle, Vector2 halfBody, float unit)
    {
        float radians = angle * Mathf.Deg2Rad;
        float cos = Mathf.Abs(Mathf.Cos(radians));
        float sin = Mathf.Abs(Mathf.Sin(radians));
        Vector2 halfBox = new Vector2(halfBody.x * cos + halfBody.y * sin, halfBody.x * sin + halfBody.y * cos);
        halfBox += Vector2.one * (CruiseClearance * unit);
        return new Bounds((Vector2)_pondCenter + position * unit, halfBox * 2f);
    }

    private Vector2 CruisePosition(float progress, out float heading)
    {
        float radians = _cruiseHeading * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        Vector2 across = new Vector2(-forward.y, forward.x);
        heading = _cruiseHeading + Mathf.Atan2(2f * _cruiseBend * progress, _cruiseDistance) * Mathf.Rad2Deg;
        return _cruiseOrigin + forward * (_cruiseDistance * progress) + across * (_cruiseBend * progress * progress);
    }

    private void DrawCruiseWake(int slot, float unit, float travel)
    {
        if (_cruiseWake == null)
        {
            var wake = new GameObject("Catfish Wake", typeof(LineRenderer));
            wake.transform.SetParent(transform, false);
            _cruiseWake = wake.GetComponent<LineRenderer>();
            _cruiseWake.sharedMaterial = _pond.sharedMaterial;
            _cruiseWake.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.5f, 1f),
                new Keyframe(1f, 0.1f));
            _cruiseWake.positionCount = 9;
        }

        SpriteRenderer fish = _fish[slot];
        Transform root = _fishRoots[slot];
        float halfLength = PondGrid.FishContentSize(fish.sprite).x * _fishVisualBaseScales[slot].x * 0.5f;
        _cruiseWake.sortingOrder = fish.sortingOrder - 1;
        _cruiseWake.widthMultiplier = 2.7f * unit;
        var color = new Color(0.77f, 0.97f, 1f, Mathf.Sin(travel * Mathf.PI) * 0.58f);
        _cruiseWake.startColor = _cruiseWake.endColor = color;
        for (int i = 0; i < _cruiseWake.positionCount; i++)
        {
            float arc = i / (float)(_cruiseWake.positionCount - 1) * 2f - 1f;
            Vector3 point = root.position - root.right * (halfLength + (9f + (1f - arc * arc) * 8f) * unit)
                + root.up * (arc * 16f * unit);
            _cruiseWake.SetPosition(i, point);
        }
        _cruiseWake.enabled = true;
    }
}
