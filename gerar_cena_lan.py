import json
import math
import sys
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Tuple

import bmesh
import bpy
from mathutils import Vector

# Caminhos (usa pasta local cartas_limpas como fallback se estiver em outro PC)
CARTAS_DEFAULT = Path(r"C:\Users\gabrd\Pictures\Digitalizações\cartas_limpas")
CARTAS_DIR = CARTAS_DEFAULT if CARTAS_DEFAULT.exists() else (Path.cwd() / "cartas_limpas")
DEFAULT_OUT_DIR = Path.cwd() / "assets_3d" / "lan"

# Dimensoes da mesa VIP de 2 lugares (metros, Blender Z-up)
TABLE_W = 2.66
TABLE_D = 1.24
FELT_W = 2.46
FELT_D = 1.04
FELT_Z = 0.760
RIM_TOP_Z = 0.790

# Mesma escala de carta do modo Solo (proporcao 5:7)
CARD_W = 0.140
CARD_H = 0.196
CARD_THICK = 0.0020
CARD_RADIUS = 0.0085
DECK_HEIGHT = 0.084

# Ancoras do mapa LAN (Blender Z-up -> convertido para Raylib Y-up)
DECK_POS = (-0.11, 0.04, FELT_Z)
DISCARD_POS = (0.11, 0.04, FELT_Z)
P1_HAND_CENTER = (-0.64, -0.27, FELT_Z + 0.0012)
P2_HAND_CENTER = (0.64, -0.27, FELT_Z + 0.0012)
ROBOT_HAND_CENTER = (0.00, 0.29, FELT_Z + 0.0012)
ROBOT_Y = 0.96
HAND_SPACING = 0.148

JOKER_IDS = [
    "coringa_01_kurama",
    "coringa_02_orochimaru",
    "coringa_03_gaara",
    "coringa_04_itachi",
]
JOKER_P1_XS = [-0.94, -0.76, -0.58, -0.40]
JOKER_P2_XS = [0.40, 0.58, 0.76, 0.94]
JOKER_STAND_Y = 0.04
JOKER_TILT_DEG = 55.0


def parse_out_dir() -> Path:
    if "--" in sys.argv:
        idx = sys.argv.index("--")
        if idx + 1 < len(sys.argv):
            return Path(sys.argv[idx + 1]).resolve()
    return DEFAULT_OUT_DIR.resolve()


def bl_to_rl(x: float, y: float, z: float) -> List[float]:
    return [round(x, 4), round(z, 4), round(-y, 4)]


def get_or_create_collection(name: str):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def link_obj(obj, col) -> None:
    col.objects.link(obj)


def set_smooth(mesh, enabled: bool = True) -> None:
    if len(mesh.polygons) > 0:
        mesh.polygons.foreach_set("use_smooth", [enabled] * len(mesh.polygons))
    mesh.update()


def set_bsdf_input(bsdf, name: str, value) -> None:
    if name in bsdf.inputs:
        bsdf.inputs[name].default_value = value


def make_mat(
    name: str,
    color: Tuple[float, float, float, float],
    roughness: float = 0.55,
    metallic: float = 0.0,
    emission: Optional[Tuple[float, float, float, float]] = None,
    emission_strength: float = 0.0,
    image_path: Optional[Path] = None,
):
    if name in bpy.data.materials:
        return bpy.data.materials[name]

    mat = bpy.data.materials.new(name=name)
    try:
        if hasattr(mat, "use_nodes") and not mat.use_nodes:
            mat.use_nodes = True
    except Exception:
        pass

    tree = mat.node_tree
    if tree is None:
        return mat

    bsdf = next((n for n in tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        bsdf = tree.nodes.new("ShaderNodeBsdfPrincipled")
        out = next((n for n in tree.nodes if n.type == "OUTPUT_MATERIAL"), None)
        if out is None:
            out = tree.nodes.new("ShaderNodeOutputMaterial")
        tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    set_bsdf_input(bsdf, "Base Color", color)
    set_bsdf_input(bsdf, "Roughness", roughness)
    set_bsdf_input(bsdf, "Metallic", metallic)
    if emission is not None and emission_strength > 0.0:
        set_bsdf_input(bsdf, "Emission Color", emission)
        set_bsdf_input(bsdf, "Emission Strength", emission_strength)

    if image_path is not None and image_path.exists():
        try:
            tex = tree.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(str(image_path), check_existing=True)
            tex.location = (bsdf.location.x - 320, bsdf.location.y)
            tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        except Exception as exc:
            print(f"Aviso: falha ao carregar imagem {image_path}: {exc}")

    return mat


def create_box(
    name: str,
    size: Tuple[float, float, float],
    loc: Tuple[float, float, float],
    mat,
    col,
    bevel: float = 0.0,
    bevel_segs: int = 2,
    rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    smooth: bool = False,
):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=bevel,
            segments=bevel_segs,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    set_smooth(mesh, smooth)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    link_obj(obj, col)
    return obj


def create_cylinder(
    name: str,
    r1: float,
    r2: float,
    depth: float,
    loc: Tuple[float, float, float],
    mat,
    col,
    segs: int = 24,
    rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    smooth: bool = True,
):
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=r1,
        radius2=r2,
        depth=depth,
    )
    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    set_smooth(mesh, smooth)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    link_obj(obj, col)
    return obj


def create_sphere(
    name: str,
    radius: float,
    loc: Tuple[float, float, float],
    mat,
    col,
    scale: Tuple[float, float, float] = (1.0, 1.0, 1.0),
    segs: int = 24,
    smooth: bool = True,
):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=max(8, segs // 2), radius=radius)
    if scale != (1.0, 1.0, 1.0):
        bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    set_smooth(mesh, smooth)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.data.materials.append(mat)
    link_obj(obj, col)
    return obj


def create_capsule_between(
    name: str,
    p0: Tuple[float, float, float],
    p1: Tuple[float, float, float],
    radius: float,
    mat,
    col,
):
    v0 = Vector(p0)
    v1 = Vector(p1)
    diff = v1 - v0
    length = diff.length
    mid = (v0 + v1) * 0.5
    quat = Vector((0.0, 0.0, 1.0)).rotation_difference(diff.normalized())
    obj = create_cylinder(name, radius, radius, length, tuple(mid), mat, col, segs=18)
    obj.rotation_euler = quat.to_euler()
    return obj


def build_rounded_slab_mesh(
    name: str,
    w: float,
    h: float,
    thickness: float,
    radius: float,
    corner_segs: int = 6,
    z_centered: bool = True,
    mat_top=None,
    mat_bottom=None,
    mat_side=None,
):
    hw, hh = w * 0.5, h * 0.5
    r = min(radius, hw * 0.45, hh * 0.45)
    z0 = -thickness * 0.5 if z_centered else 0.0
    z1 = thickness * 0.5 if z_centered else thickness

    pts: List[Tuple[float, float]] = []
    corners = [
        (hw - r, hh - r, 0.0, math.pi * 0.5),
        (-hw + r, hh - r, math.pi * 0.5, math.pi),
        (-hw + r, -hh + r, math.pi, math.pi * 1.5),
        (hw - r, -hh + r, math.pi * 1.5, math.pi * 2.0),
    ]
    for cx, cy, a0, a1 in corners:
        for i in range(corner_segs + 1):
            t = a0 + (a1 - a0) * (i / corner_segs)
            pts.append((cx + math.cos(t) * r, cy + math.sin(t) * r))

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    top_verts = [bm.verts.new((px, py, z1)) for px, py in pts]
    bot_verts = [bm.verts.new((px, py, z0)) for px, py in pts]

    f_top = bm.faces.new(top_verts)
    f_top.material_index = 0
    for loop in f_top.loops:
        co = loop.vert.co
        loop[uv_layer].uv = (max(0.0, min(1.0, (co.x + hw) / w)), max(0.0, min(1.0, (co.y + hh) / h)))

    f_bot = bm.faces.new(list(reversed(bot_verts)))
    f_bot.material_index = 1
    for loop in f_bot.loops:
        co = loop.vert.co
        loop[uv_layer].uv = (max(0.0, min(1.0, 1.0 - (co.x + hw) / w)), max(0.0, min(1.0, (co.y + hh) / h)))

    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        f_side = bm.faces.new([bot_verts[i], bot_verts[j], top_verts[j], top_verts[i]])
        f_side.material_index = 2
        u0, u1 = i / n, (i + 1) / n
        f_side.loops[0][uv_layer].uv = (u0, 0.0)
        f_side.loops[1][uv_layer].uv = (u1, 0.0)
        f_side.loops[2][uv_layer].uv = (u1, 1.0)
        f_side.loops[3][uv_layer].uv = (u0, 1.0)

    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    set_smooth(mesh, False)
    for mat in (mat_top, mat_bottom, mat_side):
        if mat is not None:
            mesh.materials.append(mat)
    return mesh


def build_sala_vault(col, mats: Dict):
    room_w, room_d, room_h = 7.8, 7.0, 3.2

    # Piso de concreto escuro em placas quadradas
    create_box("Piso_Base", (room_w, room_d, 0.05), (0, 0, -0.028), mats["concrete_dark"], col)
    tile_s = 0.96
    nx = int(room_w / tile_s)
    ny = int(room_d / tile_s)
    for ix in range(nx):
        for iy in range(ny):
            tx = -room_w * 0.5 + tile_s * (ix + 0.5)
            ty = -room_d * 0.5 + tile_s * (iy + 0.5)
            m = mats["concrete_a"] if (ix + iy) % 2 == 0 else mats["concrete_b"]
            create_box(f"Piso_Placa_{ix}_{iy}", (tile_s - 0.012, tile_s - 0.012, 0.010), (tx, ty, -0.005), m, col)

    # Plataforma de aco com friso vermelho sob a mesa VIP
    create_box("Tapete_Aco_Borda", (4.10, 2.74, 0.009), (0, 0, 0.0045), mats["steel_light"], col, bevel=0.003, bevel_segs=1)
    create_box("Tapete_Aco_Centro", (3.92, 2.56, 0.011), (0, 0, 0.0055), mats["rug_vault"], col, bevel=0.003, bevel_segs=1)
    for sy in (-1.22, 1.22):
        create_box(f"Tapete_Faixa_{sy:.1f}", (3.86, 0.035, 0.013), (0, sy, 0.0065), mats["warn_red"], col)

    # Paredes de concreto reforcado
    wt = 0.16
    create_box("Parede_Fundo", (room_w + wt * 2, wt, room_h), (0, room_d * 0.5 + wt * 0.5, room_h * 0.5), mats["concrete_wall"], col)
    create_box("Parede_Frente", (room_w + wt * 2, wt, room_h), (0, -room_d * 0.5 - wt * 0.5, room_h * 0.5), mats["concrete_wall"], col)
    create_box("Parede_Esq", (wt, room_d, room_h), (-room_w * 0.5 - wt * 0.5, 0, room_h * 0.5), mats["concrete_wall"], col)
    create_box("Parede_Dir", (wt, room_d, room_h), (room_w * 0.5 + wt * 0.5, 0, room_h * 0.5), mats["concrete_wall"], col)
    create_box("Teto", (room_w + wt * 2, room_d + wt * 2, 0.12), (0, 0, room_h + 0.06), mats["concrete_dark"], col)

    # Vigas verticais de aco nas paredes (estetica bunker industrial)
    for bx in (-3.2, -1.65, 1.65, 3.2):
        create_box(f"Viga_Fundo_{bx:.1f}", (0.18, 0.16, room_h), (bx, room_d * 0.5 - 0.08, room_h * 0.5), mats["steel_dark"], col, bevel=0.008, bevel_segs=1)
        create_box(f"Viga_Frente_{bx:.1f}", (0.18, 0.16, room_h), (bx, -room_d * 0.5 + 0.08, room_h * 0.5), mats["steel_dark"], col, bevel=0.008, bevel_segs=1)

    for by in (-2.2, 0.0, 2.2):
        create_box(f"Viga_Teto_{by:.1f}", (room_w, 0.22, 0.18), (0, by, room_h - 0.09), mats["steel_dark"], col, bevel=0.008, bevel_segs=1)

    # Tubulacao aerea exposta
    create_cylinder("Cano_Teto_1", 0.055, 0.055, room_w, (0, 1.45, room_h - 0.26), mats["steel_light"], col, segs=16, rot=(0, math.pi * 0.5, 0))
    create_cylinder("Cano_Teto_2", 0.042, 0.042, room_w, (0, 1.62, room_h - 0.28), mats["brass"], col, segs=16, rot=(0, math.pi * 0.5, 0))

    # Porta circular gigante de COFRE na parede do fundo (atras do KAI-21)
    vy = room_d * 0.5 - 0.04
    create_box("Cofre_Moldura", (2.60, 0.18, 2.60), (0, vy, 1.38), mats["steel_dark"], col, bevel=0.02, bevel_segs=2)
    create_cylinder("Cofre_Anel", 1.12, 1.12, 0.14, (0, vy - 0.07, 1.38), mats["steel_light"], col, segs=40, rot=(math.pi * 0.5, 0, 0))
    create_cylinder("Cofre_Porta", 0.96, 0.96, 0.18, (0, vy - 0.11, 1.38), mats["steel_dark"], col, segs=40, rot=(math.pi * 0.5, 0, 0))
    create_cylinder("Cofre_Miolo", 0.22, 0.22, 0.22, (0, vy - 0.17, 1.38), mats["brass"], col, segs=24, rot=(math.pi * 0.5, 0, 0))
    for i in range(6):
        ang = i * (math.pi / 3.0)
        create_box(f"Cofre_Raio_{i}", (0.045, 0.035, 0.68), (0, vy - 0.24, 1.38), mats["brass"], col, rot=(0, ang, 0))
    for side, sx in (("Esq", -1.42), ("Dir", 1.42)):
        create_box(f"Cofre_Sirene_Base_{side}", (0.12, 0.10, 0.85), (sx, vy - 0.05, 1.48), mats["steel_dark"], col)
        create_box(f"Cofre_Sirene_Luz_{side}", (0.055, 0.04, 0.72), (sx, vy - 0.09, 1.48), mats["warn_glow"], col)

    # Janela gradeada industrial a esquerda (luar frio + relampagos)
    wx = -room_w * 0.5 + 0.02
    create_box("Janela_Moldura", (0.09, 2.20, 1.18), (wx, 0.0, 1.88), mats["steel_dark"], col, bevel=0.008, bevel_segs=1)
    create_box("Janela_Vidro", (0.03, 2.02, 1.00), (wx + 0.02, 0.0, 1.88), mats["window_glow"], col)
    for gy in (-0.72, -0.36, 0.0, 0.36, 0.72):
        create_cylinder(f"Janela_Grade_{gy:.2f}", 0.018, 0.018, 1.04, (wx + 0.05, gy, 1.88), mats["steel_dark"], col, segs=10)
    create_box("Janela_Barra_H", (0.04, 2.06, 0.035), (wx + 0.05, 0.0, 1.88), mats["steel_dark"], col)

    # Rack de seguranca com 2 monitores CCTV na parede direita
    rx = room_w * 0.5 - 0.16
    create_box("Rack_Corpo", (0.30, 1.35, 1.85), (rx, -0.20, 0.925), mats["steel_dark"], col, bevel=0.01, bevel_segs=1)
    create_box("CCTV_Tela_1", (0.03, 0.52, 0.34), (rx - 0.16, -0.52, 1.56), mats["cctv_glow"], col)
    create_box("CCTV_Tela_2", (0.03, 0.52, 0.34), (rx - 0.16, 0.12, 1.56), mats["warn_glow"], col)
    create_box("CCTV_Mold_1", (0.04, 0.58, 0.40), (rx - 0.14, -0.52, 1.56), mats["steel_light"], col)
    create_box("CCTV_Mold_2", (0.04, 0.58, 0.40), (rx - 0.14, 0.12, 1.56), mats["steel_light"], col)

    # Duas luminarias industriais sobre os dois assentos + barra central vermelha
    for tag, lx in (("P1", -0.64), ("P2", 0.64)):
        create_cylinder(f"Lum_{tag}_Canopla", 0.09, 0.09, 0.04, (lx, 0, room_h - 0.02), mats["steel_light"], col, segs=20)
        create_cylinder(f"Lum_{tag}_Cabo", 0.011, 0.011, room_h - 2.08, (lx, 0, 2.08 + (room_h - 2.08) * 0.5), mats["steel_dark"], col, segs=12)
        create_cylinder(f"Lum_{tag}_Cupula", 0.30, 0.10, 0.20, (lx, 0, 2.04), mats["lamp_shade"], col, segs=28)
        create_cylinder(f"Lum_{tag}_Friso", 0.306, 0.306, 0.016, (lx, 0, 1.945), mats["brass"], col, segs=28)
        create_sphere(f"Lum_{tag}_Lamp", 0.068, (lx, 0, 1.97), mats["bulb_glow"], col, segs=18)

    create_box("Lum_Central_Barra", (0.58, 0.06, 0.05), (0, 0, 2.12), mats["steel_dark"], col)
    create_box("Lum_Central_Neon", (0.52, 0.032, 0.024), (0, 0, 2.09), mats["warn_glow"], col)


def add_felt_zone_box(prefix: str, cx: float, cy: float, w: float, d: float, mat, col):
    line_z = FELT_Z + 0.0005
    lt = 0.008
    create_box(f"{prefix}_T", (w, lt, 0.001), (cx, cy + d * 0.5, line_z), mat, col)
    create_box(f"{prefix}_B", (w, lt, 0.001), (cx, cy - d * 0.5, line_z), mat, col)
    create_box(f"{prefix}_L", (lt, d, 0.001), (cx - w * 0.5, cy, line_z), mat, col)
    create_box(f"{prefix}_R", (lt, d, 0.001), (cx + w * 0.5, cy, line_z), mat, col)


def build_mesa_vip(col, mats: Dict):
    create_box("Mesa_Base_Tampo", (TABLE_W, TABLE_D, 0.056), (0, 0, FELT_Z - 0.028), mats["steel_dark"], col, bevel=0.010, bevel_segs=2)
    create_box("Mesa_Feltro", (FELT_W + 0.02, FELT_D + 0.02, 0.012), (0, 0, FELT_Z - 0.006), mats["felt_crimson"], col)

    rim_w = (TABLE_W - FELT_W) * 0.5
    rim_d = (TABLE_D - FELT_D) * 0.5
    rim_h = 0.060
    rim_cz = RIM_TOP_Z - rim_h * 0.5
    create_box("Mesa_Borda_Fundo", (TABLE_W, rim_d, rim_h), (0, (FELT_D + rim_d) * 0.5, rim_cz), mats["wood_obsidian"], col, bevel=0.012, bevel_segs=3, smooth=True)
    create_box("Mesa_Borda_Frente", (TABLE_W, rim_d, rim_h), (0, -(FELT_D + rim_d) * 0.5, rim_cz), mats["wood_obsidian"], col, bevel=0.012, bevel_segs=3, smooth=True)
    create_box("Mesa_Borda_Esq", (rim_w, FELT_D, rim_h), (-(FELT_W + rim_w) * 0.5, 0, rim_cz), mats["wood_obsidian"], col, bevel=0.012, bevel_segs=3, smooth=True)
    create_box("Mesa_Borda_Dir", (rim_w, FELT_D, rim_h), ((FELT_W + rim_w) * 0.5, 0, rim_cz), mats["wood_obsidian"], col, bevel=0.012, bevel_segs=3, smooth=True)

    # Frisos dourados no feltro bordô + marcacoes dos assentos P1, P2 e KAI-21
    add_felt_zone_box("Friso_Geral", 0.0, 0.0, FELT_W - 0.08, FELT_D - 0.08, mats["brass"], col)
    add_felt_zone_box("Zona_P1", P1_HAND_CENTER[0], P1_HAND_CENTER[1], 0.72, 0.28, mats["brass"], col)
    add_felt_zone_box("Zona_P2", P2_HAND_CENTER[0], P2_HAND_CENTER[1], 0.72, 0.28, mats["brass"], col)
    add_felt_zone_box("Zona_Robo", ROBOT_HAND_CENTER[0], ROBOT_HAND_CENTER[1], 0.68, 0.26, mats["steel_light"], col)

    # Pedestais reforcados de aco + travessa central
    for side, px in (("Esq", -0.88), ("Dir", 0.88)):
        create_cylinder(f"Mesa_Pe_Col_{side}", 0.075, 0.062, 0.65, (px, 0, 0.385), mats["steel_dark"], col, segs=24)
        create_cylinder(f"Mesa_Pe_AnelTop_{side}", 0.095, 0.085, 0.04, (px, 0, 0.69), mats["brass"], col, segs=24)
        create_cylinder(f"Mesa_Pe_AnelBase_{side}", 0.125, 0.095, 0.05, (px, 0, 0.082), mats["steel_light"], col, segs=24)
        create_box(f"Mesa_Pe_Sapata_{side}", (0.16, 0.76, 0.062), (px, 0, 0.031), mats["steel_dark"], col, bevel=0.010, bevel_segs=2)

    create_box("Mesa_Travessa", (1.76, 0.085, 0.070), (0, 0, 0.16), mats["steel_dark"], col, bevel=0.008, bevel_segs=2)


def add_chair(prefix: str, cx: float, cy: float, rot_z: float, cushion_mat, col, mats: Dict):
    ca, sa = math.cos(rot_z), math.sin(rot_z)

    def to_world(lx: float, ly: float, lz: float) -> Tuple[float, float, float]:
        return (cx + lx * ca - ly * sa, cy + lx * sa + ly * ca, lz)

    rot = (0.0, 0.0, rot_z)
    create_box(f"{prefix}_Assento", (0.46, 0.44, 0.048), to_world(0, 0, 0.44), mats["steel_dark"], col, bevel=0.009, bevel_segs=2, rot=rot)
    create_box(f"{prefix}_Almofada", (0.41, 0.39, 0.036), to_world(0, 0.01, 0.48), cushion_mat, col, bevel=0.011, bevel_segs=2, rot=rot, smooth=True)
    for lx, ly, tag in ((-0.19, -0.18, "TE"), (0.19, -0.18, "TD"), (-0.19, 0.18, "FE"), (0.19, 0.18, "FD")):
        create_cylinder(f"{prefix}_Perna_{tag}", 0.022, 0.026, 0.425, to_world(lx, ly, 0.212), mats["steel_dark"], col, segs=16)
    for lx, tag in ((-0.19, "E"), (0.19, "D")):
        create_cylinder(f"{prefix}_Poste_{tag}", 0.021, 0.023, 0.50, to_world(lx, -0.19, 0.695), mats["steel_light"], col, segs=16)
    create_box(f"{prefix}_Encosto_Top", (0.44, 0.042, 0.22), to_world(0, -0.195, 0.84), mats["wood_obsidian"], col, bevel=0.009, bevel_segs=2, rot=rot)
    create_box(f"{prefix}_Encosto_Almof", (0.35, 0.028, 0.15), to_world(0, -0.178, 0.84), cushion_mat, col, bevel=0.008, bevel_segs=2, rot=rot, smooth=True)


def build_cadeiras_lan(col, mats: Dict):
    add_chair("Cadeira_P1", -0.64, -0.96, 0.0, mats["cushion_p1"], col, mats)
    add_chair("Cadeira_P2", 0.64, -0.96, 0.0, mats["cushion_p2"], col, mats)
    add_chair("Cadeira_Robo", 0.0, ROBOT_Y, math.pi, mats["cushion_boss"], col, mats)


def build_robo_vault(col, mats: Dict):
    ry = ROBOT_Y
    create_box("Robo_Base", (0.32, 0.24, 0.095), (0, ry, 0.535), mats["robot_body_dark"], col, bevel=0.018, bevel_segs=2, smooth=True)
    create_box("Robo_Tronco", (0.38, 0.25, 0.35), (0, ry, 0.745), mats["robot_body_dark"], col, bevel=0.026, bevel_segs=3, smooth=True)
    create_box("Robo_Peito_Painel", (0.22, 0.03, 0.18), (0, ry - 0.122, 0.76), mats["steel_dark"], col, bevel=0.006, bevel_segs=1)
    create_sphere("Robo_Core_LED", 0.032, (0, ry - 0.125, 0.76), mats["robot_eye"], col, segs=20)

    # Gravata dourada VIP
    create_box("Robo_Gravata_E", (0.070, 0.02, 0.044), (-0.038, ry - 0.132, 0.885), mats["brass"], col, rot=(0, 0.22, 0), bevel=0.004, bevel_segs=1)
    create_box("Robo_Gravata_D", (0.070, 0.02, 0.044), (0.038, ry - 0.132, 0.885), mats["brass"], col, rot=(0, -0.22, 0), bevel=0.004, bevel_segs=1)
    create_sphere("Robo_Gravata_Centro", 0.018, (0, ry - 0.136, 0.885), mats["warn_red"], col, segs=16)

    # Cabeca CRT mantendo offsets exatos dos olhos
    create_cylinder("Robo_Pescoco", 0.056, 0.066, 0.08, (0, ry, 0.955), mats["steel_dark"], col, segs=20)
    create_box("Robo_Cabeca", (0.35, 0.25, 0.27), (0, ry, 1.13), mats["robot_body_dark"], col, bevel=0.034, bevel_segs=3, smooth=True)
    create_box("Robo_Visor", (0.27, 0.028, 0.19), (0, ry - 0.122, 1.135), mats["robot_screen"], col, bevel=0.012, bevel_segs=2, smooth=True)

    create_sphere("Robo_Olho_E", 0.032, (-0.062, ry - 0.136, 1.158), mats["robot_eye"], col, scale=(1.0, 0.35, 1.15), segs=20)
    create_sphere("Robo_Olho_D", 0.032, (0.062, ry - 0.136, 1.158), mats["robot_eye"], col, scale=(1.0, 0.35, 1.15), segs=20)
    create_box("Robo_Boca", (0.075, 0.012, 0.012), (0, ry - 0.136, 1.095), mats["robot_eye"], col, bevel=0.003, bevel_segs=1)

    for side, sx in (("E", -0.190), ("D", 0.190)):
        create_cylinder(f"Robo_Orelha_{side}", 0.048, 0.048, 0.036, (sx, ry, 1.13), mats["brass"], col, segs=20, rot=(0, math.pi * 0.5, 0))
    create_cylinder("Robo_Antena_Haste", 0.010, 0.006, 0.13, (0, ry + 0.02, 1.325), mats["steel_dark"], col, segs=12)
    create_sphere("Robo_Antena_Ponta", 0.024, (0, ry + 0.02, 1.40), mats["robot_eye"], col, segs=18)

    for side, sign in (("E", -1.0), ("D", 1.0)):
        shoulder = (sign * 0.24, ry - 0.01, 0.86)
        elbow = (sign * 0.32, ry - 0.18, 0.815)
        hand = (sign * 0.22, 0.63, 0.808)
        create_sphere(f"Robo_Ombro_{side}", 0.052, shoulder, mats["steel_light"], col, segs=18)
        create_capsule_between(f"Robo_Braco_{side}", shoulder, elbow, 0.036, mats["robot_body_dark"], col)
        create_sphere(f"Robo_Cotovelo_{side}", 0.038, elbow, mats["steel_light"], col, segs=16)
        create_capsule_between(f"Robo_Antebraco_{side}", elbow, hand, 0.032, mats["robot_body_dark"], col)
        create_sphere(f"Robo_Mao_{side}", 0.040, hand, mats["brass"], col, scale=(1.05, 1.15, 0.65), segs=18)


def add_chip_stack(prefix: str, cx: float, cy: float, count: int, mat_main, mat_trim, col, seed_idx: int):
    chip_r = 0.022
    chip_h = 0.0046
    for i in range(count):
        jx = math.sin(i * 1.9 + seed_idx) * 0.0014
        jy = math.cos(i * 2.3 + seed_idx) * 0.0014
        m = mat_main if i % 4 != 3 else mat_trim
        create_cylinder(f"{prefix}_{i:02d}", chip_r, chip_r, chip_h, (cx + jx, cy + jy, FELT_Z + chip_h * (i + 0.5)), m, col, segs=22)


def add_joker_stand(prefix: str, sx: float, sy: float, accent_mat, col, mats: Dict):
    tilt_rad = math.radians(JOKER_TILT_DEG)
    create_box(f"{prefix}_Base", (0.132, 0.056, 0.014), (sx, sy, FELT_Z + 0.007), mats["steel_dark"], col, bevel=0.003, bevel_segs=1)
    create_box(f"{prefix}_Trava", (0.128, 0.010, 0.018), (sx, sy - 0.020, FELT_Z + 0.017), accent_mat, col, bevel=0.002, bevel_segs=1)
    create_box(f"{prefix}_Apoio", (0.105, 0.008, 0.085), (sx, sy + 0.014, FELT_Z + 0.045), mats["steel_light"], col, bevel=0.002, bevel_segs=1, rot=(-(math.pi * 0.5 - tilt_rad), 0.0, 0.0))


def build_decoracao_lan(col, mats: Dict):
    # Pilhas de fichas dos 2 jogadores e do dealer
    add_chip_stack("Ficha_P1_Ouro", -1.11, -0.34, 8, mats["brass"], mats["chip_black"], col, 1)
    add_chip_stack("Ficha_P1_Azul", -1.07, -0.41, 6, mats["chip_gold"], mats["card_edge"], col, 2)
    add_chip_stack("Ficha_P2_Ouro", 1.11, -0.34, 8, mats["brass"], mats["chip_black"], col, 3)
    add_chip_stack("Ficha_P2_Pret", 1.07, -0.41, 6, mats["chip_black"], mats["card_edge"], col, 4)
    add_chip_stack("Ficha_Robo_E", -0.48, 0.34, 9, mats["chip_black"], mats["card_edge"], col, 5)
    add_chip_stack("Ficha_Robo_D", 0.48, 0.34, 9, mats["warn_red"], mats["card_edge"], col, 6)

    # Bandeja central de descarte (ao lado direito do baralho)
    dx, dy, dz = DISCARD_POS
    create_box("Descarte_Base", (0.165, 0.220, 0.008), (dx, dy, dz + 0.004), mats["steel_dark"], col, bevel=0.002, bevel_segs=1)
    create_box("Descarte_Parede_Esq", (0.010, 0.220, 0.042), (dx - 0.078, dy, dz + 0.025), mats["brass"], col, bevel=0.002, bevel_segs=1)
    create_box("Descarte_Parede_Dir", (0.010, 0.220, 0.042), (dx + 0.078, dy, dz + 0.025), mats["brass"], col, bevel=0.002, bevel_segs=1)
    create_box("Descarte_Parede_Fundo", (0.165, 0.010, 0.042), (dx, dy + 0.105, dz + 0.025), mats["brass"], col, bevel=0.002, bevel_segs=1)

    # Suportes de Coringa (4 para P1, 4 para P2)
    for i, sx in enumerate(JOKER_P1_XS, start=1):
        add_joker_stand(f"Suporte_P1_{i}", sx, JOKER_STAND_Y, mats["brass"], col, mats)
    for i, sx in enumerate(JOKER_P2_XS, start=1):
        add_joker_stand(f"Suporte_P2_{i}", sx, JOKER_STAND_Y, mats["steel_light"], col, mats)


def build_card_and_deck(col_card, col_deck, mats: Dict):
    card_mesh = build_rounded_slab_mesh(
        "Carta_3D_Mesh", CARD_W, CARD_H, CARD_THICK, CARD_RADIUS,
        corner_segs=6, z_centered=True,
        mat_top=mats["card_front"], mat_bottom=mats["card_back"], mat_side=mats["card_edge"],
    )
    card_obj = bpy.data.objects.new("Carta_3D", card_mesh)
    link_obj(card_obj, col_card)

    deck_mesh = build_rounded_slab_mesh(
        "Baralho_Pilha_Mesh", CARD_W, CARD_H, DECK_HEIGHT, CARD_RADIUS,
        corner_segs=6, z_centered=False,
        mat_top=mats["card_back"], mat_bottom=mats["card_edge"], mat_side=mats["deck_side"],
    )
    deck_obj = bpy.data.objects.new("Baralho_Pilha", deck_mesh)
    link_obj(deck_obj, col_deck)
    return card_obj, deck_obj


def build_preview_only(col_prev, deck_obj, mats: Dict):
    prev_deck = deck_obj.copy()
    prev_deck.name = "Preview_Baralho"
    prev_deck.location = DECK_POS
    link_obj(prev_deck, col_prev)

    tilt_rad = math.radians(JOKER_TILT_DEG)
    half_h_proj_z = (CARD_H * 0.5) * math.sin(tilt_rad)
    half_h_proj_y = (CARD_H * 0.5) * math.cos(tilt_rad)
    for tag, xs in (("P1", JOKER_P1_XS), ("P2", JOKER_P2_XS)):
        for jid, sx in zip(JOKER_IDS, xs):
            m_j = make_mat(f"Mat_Prev_{tag}_{jid}", (0.95, 0.95, 0.95, 1.0), roughness=0.45, image_path=CARTAS_DIR / "coringas" / f"{jid}.png")
            mesh = build_rounded_slab_mesh(
                f"Prev_{tag}_{jid}_Mesh", CARD_W, CARD_H, CARD_THICK, CARD_RADIUS,
                z_centered=True, mat_top=m_j, mat_bottom=mats["card_back"], mat_side=mats["card_edge"],
            )
            obj = bpy.data.objects.new(f"Preview_{tag}_{jid}", mesh)
            obj.location = (sx, JOKER_STAND_Y - 0.008 + half_h_proj_y * 0.35, FELT_Z + 0.015 + half_h_proj_z)
            obj.rotation_euler = (tilt_rad, 0.0, 0.0)
            link_obj(obj, col_prev)


def setup_lights_and_camera(col_env):
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    cam_data = bpy.data.cameras.new("Camera_LAN")
    cam_data.lens = 26.0
    cam_obj = bpy.data.objects.new("Camera_LAN", cam_data)
    cam_obj.location = (0.0, -1.96, 1.76)
    direction = Vector((0.0, 0.08, 0.80)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    link_obj(cam_obj, col_env)
    scene.camera = cam_obj


def export_glb(objs: Iterable, filepath: Path) -> None:
    obj_list = list(objs)
    if not obj_list:
        return
    for o in bpy.data.objects:
        o.select_set(False)
    for o in obj_list:
        o.hide_viewport = False
        o.select_set(True)
    bpy.context.view_layer.objects.active = obj_list[0]
    supported = set(bpy.ops.export_scene.gltf.get_rna_type().properties.keys())
    wanted = {
        "filepath": str(filepath),
        "export_format": "GLB",
        "use_selection": True,
        "export_yup": True,
        "export_apply": True,
        "export_texcoords": True,
        "export_normals": True,
        "export_materials": "EXPORT",
    }
    kwargs = {k: v for k, v in wanted.items() if k in supported}
    bpy.ops.export_scene.gltf(**kwargs)
    print(f"Exportado: {filepath} ({len(obj_list)} objetos)")


def write_layout_json(out_dir: Path) -> None:
    tilt_rad = math.radians(JOKER_TILT_DEG)
    half_h_proj_z = (CARD_H * 0.5) * math.sin(tilt_rad)
    half_h_proj_y = (CARD_H * 0.5) * math.cos(tilt_rad)

    def make_slots(xs: List[float]):
        return [
            {
                "id": jid,
                "posicao_raylib": bl_to_rl(sx, JOKER_STAND_Y - 0.008 + half_h_proj_y * 0.35, FELT_Z + 0.015 + half_h_proj_z),
                "rotacao_x_graus": JOKER_TILT_DEG,
            }
            for jid, sx in zip(JOKER_IDS, xs)
        ]

    layout = {
        "sistema_coordenadas": "Raylib / glTF Y-up (metros) - Mapa LAN Cofre",
        "mesa": {
            "feltro_y": FELT_Z,
            "borda_topo_y": RIM_TOP_Z,
            "largura_feltro": FELT_W,
            "profundidade_feltro": FELT_D,
        },
        "carta": {
            "largura": CARD_W,
            "altura": CARD_H,
            "espessura": CARD_THICK,
            "raio_canto": CARD_RADIUS,
            "espacamento_mao": HAND_SPACING,
        },
        "ancoras": {
            "baralho_base_raylib": bl_to_rl(*DECK_POS),
            "baralho_altura_max": DECK_HEIGHT,
            "descarte_raylib": bl_to_rl(*DISCARD_POS),
            "mao_jogador_centro_raylib": bl_to_rl(*P1_HAND_CENTER),
            "mao_jogador2_centro_raylib": bl_to_rl(*P2_HAND_CENTER),
            "mao_robo_centro_raylib": bl_to_rl(*ROBOT_HAND_CENTER),
            "robo_pivot_raylib": bl_to_rl(0.0, ROBOT_Y, 0.0),
            "coringas": make_slots(JOKER_P1_XS),
            "coringas_p2": make_slots(JOKER_P2_XS),
        },
        "cameras": {
            "mesa": {
                "posicao": bl_to_rl(0.0, -1.96, 1.76),
                "alvo": bl_to_rl(0.0, 0.08, 0.80),
                "fov": 48.0,
            },
            "jogador1": {
                "posicao": bl_to_rl(-0.62, -1.42, 1.48),
                "alvo": bl_to_rl(-0.52, 0.02, 0.80),
                "fov": 46.0,
            },
            "jogador2": {
                "posicao": bl_to_rl(0.62, -1.42, 1.48),
                "alvo": bl_to_rl(0.52, 0.02, 0.80),
                "fov": 46.0,
            },
            "robo": {
                "posicao": bl_to_rl(0.0, -1.28, 1.35),
                "alvo": bl_to_rl(0.0, ROBOT_Y, 1.12),
                "fov": 42.0,
            },
        },
    }

    layout_path = out_dir / "scene_layout.json"
    layout_path.write_text(json.dumps(layout, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"Exportado: {layout_path}")


def main() -> None:
    out_dir = parse_out_dir()
    out_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    back_png = CARTAS_DIR / "versos" / "verso_01.png"
    mats = {
        "concrete_a": make_mat("Mat_Concreto_A", (0.14, 0.145, 0.155, 1.0), roughness=0.82),
        "concrete_b": make_mat("Mat_Concreto_B", (0.115, 0.12, 0.13, 1.0), roughness=0.86),
        "concrete_dark": make_mat("Mat_Concreto_Esc", (0.08, 0.085, 0.095, 1.0), roughness=0.88),
        "concrete_wall": make_mat("Mat_Parede_Concreto", (0.16, 0.165, 0.175, 1.0), roughness=0.84),
        "steel_dark": make_mat("Mat_Aco_Escuro", (0.10, 0.11, 0.125, 1.0), roughness=0.40, metallic=0.82),
        "steel_light": make_mat("Mat_Aco_Claro", (0.34, 0.36, 0.40, 1.0), roughness=0.32, metallic=0.86),
        "wood_obsidian": make_mat("Mat_Madeira_Obsidiana", (0.09, 0.065, 0.055, 1.0), roughness=0.36),
        "felt_crimson": make_mat("Mat_Feltro_Bordo", (0.28, 0.036, 0.045, 1.0), roughness=0.88),
        "rug_vault": make_mat("Mat_Tapete_Cofre", (0.12, 0.13, 0.15, 1.0), roughness=0.90),
        "brass": make_mat("Mat_Latao", (0.78, 0.58, 0.22, 1.0), roughness=0.26, metallic=0.90),
        "warn_red": make_mat("Mat_Verm_Alerta", (0.68, 0.08, 0.09, 1.0), roughness=0.42),
        "warn_glow": make_mat("Mat_Neon_Verm", (1.0, 0.12, 0.14, 1.0), roughness=0.15, emission=(1.0, 0.12, 0.14, 1.0), emission_strength=4.5),
        "cctv_glow": make_mat("Mat_CCTV", (0.14, 0.65, 0.85, 1.0), roughness=0.18, emission=(0.14, 0.65, 0.85, 1.0), emission_strength=2.8),
        "window_glow": make_mat("Mat_Janela", (0.22, 0.34, 0.54, 1.0), roughness=0.12, emission=(0.24, 0.36, 0.60, 1.0), emission_strength=1.9),
        "lamp_shade": make_mat("Mat_Cupula_Aco", (0.15, 0.16, 0.18, 1.0), roughness=0.34, metallic=0.72),
        "bulb_glow": make_mat("Mat_Lampada", (1.0, 0.88, 0.66, 1.0), roughness=0.15, emission=(1.0, 0.84, 0.58, 1.0), emission_strength=6.0),
        "cushion_p1": make_mat("Mat_Almof_P1", (0.08, 0.26, 0.32, 1.0), roughness=0.72),
        "cushion_p2": make_mat("Mat_Almof_P2", (0.34, 0.12, 0.06, 1.0), roughness=0.72),
        "cushion_boss": make_mat("Mat_Almof_Boss", (0.18, 0.04, 0.05, 1.0), roughness=0.70),
        "robot_body_dark": make_mat("Mat_Robo_Cofre", (0.28, 0.30, 0.34, 1.0), roughness=0.30, metallic=0.78),
        "robot_screen": make_mat("Mat_Robo_Tela", (0.03, 0.04, 0.06, 1.0), roughness=0.12),
        "robot_eye": make_mat("Mat_Robo_LED", (1.0, 0.18, 0.20, 1.0), roughness=0.10, emission=(1.0, 0.16, 0.18, 1.0), emission_strength=4.8),
        "chip_gold": make_mat("Mat_Ficha_Ciano", (0.12, 0.58, 0.72, 1.0), roughness=0.38),
        "chip_black": make_mat("Mat_Ficha_Pret", (0.08, 0.08, 0.09, 1.0), roughness=0.38),
        "card_front": make_mat("Mat_Carta_Frente", (0.96, 0.95, 0.93, 1.0), roughness=0.42),
        "card_back": make_mat("Mat_Carta_Verso", (0.95, 0.95, 0.95, 1.0), roughness=0.42, image_path=back_png),
        "card_edge": make_mat("Mat_Carta_Borda", (0.93, 0.92, 0.89, 1.0), roughness=0.55),
        "deck_side": make_mat("Mat_Baralho_Lado", (0.87, 0.85, 0.81, 1.0), roughness=0.65),
    }

    col_sala = get_or_create_collection("Sala")
    col_mesa = get_or_create_collection("Mesa")
    col_cadeiras = get_or_create_collection("Cadeiras")
    col_robo = get_or_create_collection("Robo")
    col_deco = get_or_create_collection("Decoracao")
    col_carta = get_or_create_collection("Carta_3D")
    col_baralho = get_or_create_collection("Baralho_Pilha")
    col_prev = get_or_create_collection("Preview_Only")
    col_env = get_or_create_collection("Ambiente")

    build_sala_vault(col_sala, mats)
    build_mesa_vip(col_mesa, mats)
    build_cadeiras_lan(col_cadeiras, mats)
    build_robo_vault(col_robo, mats)
    build_decoracao_lan(col_deco, mats)
    card_obj, deck_obj = build_card_and_deck(col_carta, col_baralho, mats)
    build_preview_only(col_prev, deck_obj, mats)
    setup_lights_and_camera(col_env)

    export_glb(col_sala.objects, out_dir / "sala.glb")
    export_glb(col_mesa.objects, out_dir / "mesa.glb")
    export_glb(col_cadeiras.objects, out_dir / "cadeiras.glb")
    export_glb(col_robo.objects, out_dir / "robo_oponente.glb")
    export_glb(col_deco.objects, out_dir / "decoracao.glb")
    export_glb([card_obj], out_dir / "carta_3d.glb")
    export_glb([deck_obj], out_dir / "baralho_pilha.glb")

    write_layout_json(out_dir)

    card_obj.hide_viewport = True
    deck_obj.hide_viewport = True
    card_obj.hide_render = True
    deck_obj.hide_render = True

    blend_path = out_dir / "cena_blackjack_lan.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    print(f"Cena LAN salva em: {blend_path}")


if __name__ == "__main__":
    main()