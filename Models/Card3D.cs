using System.Numerics;
using Raylib_cs;

namespace Blackjack21.Models;

public sealed class Card3D
{
    public CartaDto Data { get; }
    public Vector3 Position { get; set; }
    public float YawDeg { get; set; }
    public float TiltXDeg { get; set; }
    public float FlipDeg { get; set; } // 0 = face cima, 180 = verso cima
    public float Scale { get; set; } = 1.0f;

    public float HoverAmount { get; set; }
    public bool IsHovered { get; set; }
    public bool IsSelected { get; set; }
    public bool IsDimmed { get; set; }
    public bool IsActiveGlow { get; set; }
    public bool IsPeeked { get; set; }
    public Color GlowColor { get; set; } = Color.Gold;

    public bool IsMoving => _animTime < _animDuration;

    private Vector3 _startPos;
    private Vector3 _targetPos;
    private float _startYaw;
    private float _targetYaw;
    private float _startTiltX;
    private float _targetTiltX;
    private float _startFlip;
    private float _targetFlip;
    private float _arcHeight;
    private float _animTime;
    private float _animDuration;

    public Card3D(CartaDto data, Vector3 startPos, float startFlipDeg = 180f)
    {
        Data = data;
        Position = startPos;
        _startPos = startPos;
        _targetPos = startPos;
        FlipDeg = startFlipDeg;
        _startFlip = startFlipDeg;
        _targetFlip = startFlipDeg;
    }

    public void MoveTo(
        Vector3 targetPos,
        float duration,
        float arcHeight = 0.0f,
        float? targetFlipDeg = null,
        float? targetYawDeg = null,
        float? targetTiltXDeg = null)
    {
        _startPos = Position;
        _targetPos = targetPos;
        _startFlip = FlipDeg;
        _targetFlip = targetFlipDeg ?? FlipDeg;
        _startYaw = YawDeg;
        _targetYaw = targetYawDeg ?? YawDeg;
        _startTiltX = TiltXDeg;
        _targetTiltX = targetTiltXDeg ?? TiltXDeg;
        _arcHeight = arcHeight;
        _animTime = 0f;
        _animDuration = Math.Max(0.01f, duration);
    }

    public void FlipTo(float targetFlipDeg, float duration = 0.28f)
    {
        MoveTo(_targetPos, duration, 0.045f, targetFlipDeg, _targetYaw, _targetTiltX);
    }

    public void Update(float dt)
    {
        if (_animTime < _animDuration)
        {
            _animTime = Math.Min(_animDuration, _animTime + dt);
            float u = _animTime / _animDuration;
            float eased = 1f - MathF.Pow(1f - u, 3f);

            var p = Vector3.Lerp(_startPos, _targetPos, eased);
            p.Y += MathF.Sin(u * MathF.PI) * _arcHeight;
            Position = p;

            FlipDeg = _startFlip + (_targetFlip - _startFlip) * eased;
            YawDeg = _startYaw + (_targetYaw - _startYaw) * eased;
            TiltXDeg = _startTiltX + (_targetTiltX - _startTiltX) * eased;
        }

        float hoverTarget = IsHovered ? 1f : (IsSelected ? 0.65f : 0f);
        HoverAmount += (hoverTarget - HoverAmount) * Math.Min(1f, dt * 12f);
    }
}