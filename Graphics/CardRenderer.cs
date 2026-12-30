using System.Numerics;
using Blackjack21.Models;
using Raylib_cs;

namespace Blackjack21.Graphics;

public sealed class CardRenderer
{
    private readonly SceneAssets _assets;
    private readonly float _w;
    private readonly float _h;
    private readonly float _faceOffset;

    public float Width => _w;
    public float Height => _h;

    public CardRenderer(SceneAssets assets)
    {
        _assets = assets;
        _w = assets.Layout.Carta.Largura;
        _h = assets.Layout.Carta.Altura;
        _faceOffset = assets.Layout.Carta.Espessura * 0.5f + 0.00035f;
    }

    public void GetBaseWorldQuad(Card3D card, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
    {
        float hw = _w * 0.5f;
        float hh = _h * 0.5f;
        const float d2r = MathF.PI / 180f;

        var mat =
            Matrix4x4.CreateScale(card.Scale) *
            Matrix4x4.CreateRotationZ(card.FlipDeg * d2r) *
            Matrix4x4.CreateRotationX(card.TiltXDeg * d2r) *
            Matrix4x4.CreateRotationY(card.YawDeg * d2r) *
            Matrix4x4.CreateTranslation(card.Position);

        p0 = Vector3.Transform(new Vector3(-hw, 0f, -hh), mat);
        p1 = Vector3.Transform(new Vector3(-hw, 0f, +hh), mat);
        p2 = Vector3.Transform(new Vector3(+hw, 0f, +hh), mat);
        p3 = Vector3.Transform(new Vector3(+hw, 0f, -hh), mat);
    }

    public void DrawCard(Card3D card, CartaDto versoDto)
    {
        var frontTex = _assets.GetCardTexture(card.Data);
        var backTex = _assets.GetCardTexture(versoDto);

        float lift = Math.Max(card.HoverAmount, card.IsSelected ? 0.72f : 0f);
        float liftY = lift * 0.026f;
        float liftZ = card.TiltXDeg > 5f ? lift * 0.018f : 0f;

        Rlgl.PushMatrix();
        Rlgl.Translatef(card.Position.X, card.Position.Y + liftY, card.Position.Z + liftZ);
        Rlgl.Rotatef(card.YawDeg, 0f, 1f, 0f);
        Rlgl.Rotatef(card.TiltXDeg, 1f, 0f, 0f);
        Rlgl.Rotatef(card.FlipDeg, 0f, 0f, 1f);
        Rlgl.Scalef(card.Scale, card.Scale, card.Scale);

        if (card.IsActiveGlow || card.IsSelected || card.HoverAmount > 0.05f || card.IsPeeked)
        {
            byte alpha = (byte)(card.IsSelected ? 235 : card.IsActiveGlow ? 215 : card.IsPeeked ? 190 : (int)(card.HoverAmount * 200));
            var baseCol = card.IsSelected
                ? new Color((byte)245, (byte)204, (byte)86, alpha)
                : card.IsPeeked
                    ? new Color((byte)46, (byte)228, (byte)255, alpha)
                    : new Color(card.GlowColor.R, card.GlowColor.G, card.GlowColor.B, alpha);

            Rlgl.PushMatrix();
            Rlgl.Translatef(0f, -0.00065f, 0f);
            Rlgl.Scalef(card.IsSelected ? 1.095f : 1.075f, 0.38f, card.IsSelected ? 1.075f : 1.06f);
            Raylib.DrawModel(_assets.CartaSlab, Vector3.Zero, 1f, baseCol);
            Rlgl.PopMatrix();
        }

        Color bodyTint = card.IsDimmed
            ? new Color((byte)115, (byte)118, (byte)125, (byte)255)
            : new Color((byte)242, (byte)238, (byte)230, (byte)255);
        Color faceTint = card.IsDimmed
            ? new Color((byte)115, (byte)118, (byte)128, (byte)255)
            : new Color((byte)255, (byte)250, (byte)242, (byte)255);

        Rlgl.PushMatrix();
        Rlgl.Scalef(0.992f, 1f, 0.992f);
        Raylib.DrawModel(_assets.CartaSlab, Vector3.Zero, 1f, bodyTint);
        Rlgl.PopMatrix();

        DrawFaceQuad(frontTex, +_faceOffset, normalUp: true, faceTint);
        DrawFaceQuad(backTex, -_faceOffset, normalUp: false, faceTint);

        Rlgl.PopMatrix();
    }

    public void DrawDeckTopBack(Vector3 basePos, float deckHeight, CartaDto versoDto)
    {
        var backTex = _assets.GetCardTexture(versoDto);
        Rlgl.PushMatrix();
        Rlgl.Translatef(basePos.X, basePos.Y + deckHeight + 0.0005f, basePos.Z);
        DrawFaceQuad(backTex, 0f, normalUp: true, new Color((byte)252, (byte)246, (byte)238, (byte)255));
        Rlgl.PopMatrix();
    }

    private void DrawFaceQuad(Texture2D tex, float y, bool normalUp, Color tint)
    {
        float hw = _w * 0.5f;
        float hh = _h * 0.5f;

        Rlgl.SetTexture(tex.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);

        if (normalUp)
        {
            Rlgl.Normal3f(0f, 1f, 0f);
            Rlgl.TexCoord2f(0f, 0f); Rlgl.Vertex3f(-hw, y, -hh);
            Rlgl.TexCoord2f(0f, 1f); Rlgl.Vertex3f(-hw, y, +hh);
            Rlgl.TexCoord2f(1f, 1f); Rlgl.Vertex3f(+hw, y, +hh);
            Rlgl.TexCoord2f(1f, 0f); Rlgl.Vertex3f(+hw, y, -hh);
        }
        else
        {
            Rlgl.Normal3f(0f, -1f, 0f);
            Rlgl.TexCoord2f(0f, 0f); Rlgl.Vertex3f(+hw, y, -hh);
            Rlgl.TexCoord2f(0f, 1f); Rlgl.Vertex3f(+hw, y, +hh);
            Rlgl.TexCoord2f(1f, 1f); Rlgl.Vertex3f(-hw, y, +hh);
            Rlgl.TexCoord2f(1f, 0f); Rlgl.Vertex3f(-hw, y, -hh);
        }

        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}