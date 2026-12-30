import json
import math
import sys
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Tuple

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

# Caminhos
CARTAS_DIR = Path(r"C:\Users\gabrd\Pictures\Digitalizações\cartas_limpas")
DEFAULT_OUT_DIR = Path.cwd() / "assets_3d"

# Dimensões principais (metros, Blender Z-up)
TABLE_W = 1.84
TABLE_D = 1.14
FELT_W = 1.64
FELT_D = 0.94
FELT_Z = 0.760
RIM_TOP_Z = 0.785

# Carta Poker em escala 3D (~2.2x real, proporção exata 750:1050 = 5:7)
CARD_W = 0.140
CARD_H = 0.196
CARD_THICK = 0.0020
CARD_RADIUS = 0.0085
DECK_HEIGHT = 0.084

# Coordenadas das âncoras de jogo (Blender Z-up)
DECK_POS = (-0.48, 0.02, FELT_Z)
DISCARD_POS = (-0.68, 0.02, FELT_Z)
PLAYER_HAND_CENTER = (-0.06, -0.26, FELT_Z + 0.0012)
ROBOT_HAND_CENTER = (0.00, 0.26, FELT_Z + 0.0012)
HAND_SPACING = 0.158
JOKER_IDS = [
    "coringa_01_kurama",
    "coringa_02_orochimaru",
    "coringa_03_gaara",
    "coringa_04_itachi",
]
JOKER_STAND_XS = [0.21, 0.37, 0.53, 0.69]
JOKER_STAND_Y = -0.01
JOKER_TILT_DEG = 55.0


def parse_out_dir() -> Path:
    if "--" in sys.argv:
        idx = sys.argv.index("--")
        if idx + 1 < len(sys.argv):
            return Path(sys.argv[idx + 1]).resolve()
    return DEFAULT_OUT_DIR.resolve()


def bl_to_rl(x: float, y: float, z: float) -> List[float]:
    """Converte coordenada Blender (Z-up) para glTF/Raylib (Y-up)."""
    return [round(x, 4), round(z, 4), round(-y, 4)]


def get_or_create_collection(name: str, parent=None):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    target = parent if parent is not None else bpy.context.scene.collection
    target.children.link(col)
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

    # Frente (+Z)
    f_top = bm.faces.new(top_verts)
    f_top.material_index = 0
    for loop in f_top.loops:
        co = loop.vert.co
        u = max(0.0, min(1.0, (co.x + hw) / w))
        v = max(0.0, min(1.0, (co.y + hh) / h))
        loop[uv_layer].uv = (u, v)

    # Verso (-Z) - espelhado em U para ler certo ao virar no eixo vertical
    f_bot = bm.faces.new(list(reversed(bot_verts)))
    f_bot.material_index = 1
    for loop in f_bot.loops:
        co = loop.vert.co
        u = max(0.0, min(1.0, 1.0 - (co.x + hw) / w))
        v = max(0.0, min(1.0, (co.y + hh) / h))
        loop[uv_layer].uv = (u, v)

    # Borda lateral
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


def build_sala(col, mats: Dict):
    room_w, room_d, room_h = 6.2, 6.2, 3.1

    # Piso em réguas de madeira (leve variação tonal)
    create_box("Piso_Base", (room_w, room_d, 0.04), (0, 0, -0.025), mats["wood_floor_b"], col)
    plank_w = 0.31
    num_planks = int(room_w / plank_w)
    for i in range(num_planks):
        px = -room_w * 0.5 + plank_w * (i + 0.5)
        m = mats["wood_floor_a"] if i % 2 == 0 else mats["wood_floor_b"]
        create_box(f"Piso_Regua_{i:02d}", (plank_w - 0.004, room_d, 0.012), (px, 0, -0.006), m, col, bevel=0.002, bevel_segs=1)

    # Tapete sob a mesa
    create_box("Tapete_Borda", (3.24, 2.54, 0.008), (0, 0, 0.004), mats["brass"], col, bevel=0.002, bevel_segs=1)
    create_box("Tapete_Centro", (3.10, 2.40, 0.010), (0, 0, 0.005), mats["rug"], col, bevel=0.003, bevel_segs=1)

    # Paredes (quatro lados para não aparecer vazio ao orbitar)
    wt = 0.14
    create_box("Parede_Fundo", (room_w + wt * 2, wt, room_h), (0, room_d * 0.5 + wt * 0.5, room_h * 0.5), mats["wall"], col)
    create_box("Parede_Frente", (room_w + wt * 2, wt, room_h), (0, -room_d * 0.5 - wt * 0.5, room_h * 0.5), mats["wall"], col)
    create_box("Parede_Esq", (wt, room_d, room_h), (-room_w * 0.5 - wt * 0.5, 0, room_h * 0.5), mats["wall"], col)
    create_box("Parede_Dir", (wt, room_d, room_h), (room_w * 0.5 + wt * 0.5, 0, room_h * 0.5), mats["wall"], col)
    create_box("Teto", (room_w + wt * 2, room_d + wt * 2, 0.10), (0, 0, room_h + 0.05), mats["ceiling"], col)

    # Rodapés de madeira escura
    rh, rt = 0.12, 0.03
    create_box("Rodape_Fundo", (room_w, rt, rh), (0, room_d * 0.5 - rt * 0.5, rh * 0.5), mats["wood_dark"], col, bevel=0.003, bevel_segs=1)
    create_box("Rodape_Frente", (room_w, rt, rh), (0, -room_d * 0.5 + rt * 0.5, rh * 0.5), mats["wood_dark"], col, bevel=0.003, bevel_segs=1)
    create_box("Rodape_Esq", (rt, room_d, rh), (-room_w * 0.5 + rt * 0.5, 0, rh * 0.5), mats["wood_dark"], col, bevel=0.003, bevel_segs=1)
    create_box("Rodape_Dir", (rt, room_d, rh), (room_w * 0.5 - rt * 0.5, 0, rh * 0.5), mats["wood_dark"], col, bevel=0.003, bevel_segs=1)

    # Quadros decorativos na parede do fundo (atrás do robô)
    for idx, qx in enumerate((-1.25, 0.0, 1.25), start=1):
        create_box(f"Quadro_Moldura_{idx}", (0.82, 0.045, 0.62), (qx, room_d * 0.5 - 0.025, 1.68), mats["wood_dark"], col, bevel=0.006, bevel_segs=1)
        inner_mat = mats["art_red"] if idx == 2 else mats["art_slate"]
        create_box(f"Quadro_Tela_{idx}", (0.72, 0.02, 0.52), (qx, room_d * 0.5 - 0.045, 1.68), inner_mat, col)
        create_box(f"Quadro_Detalhe_{idx}", (0.20, 0.022, 0.20), (qx, room_d * 0.5 - 0.048, 1.68), mats["brass"], col, rot=(0, math.pi * 0.25, 0))

    # Janela estilizada na parede esquerda (luz fria noturna/entardecer)
    wx = -room_w * 0.5 + 0.02
    create_box("Janela_Moldura", (0.06, 1.70, 1.28), (wx, 0.0, 1.66), mats["wood_dark"], col, bevel=0.006, bevel_segs=1)
    create_box("Janela_Vidro", (0.03, 1.54, 1.12), (wx + 0.02, 0.0, 1.66), mats["window_glow"], col)
    create_box("Janela_Div_V", (0.05, 0.04, 1.14), (wx + 0.03, 0.0, 1.66), mats["wood_dark"], col)
    create_box("Janela_Div_H", (0.05, 1.56, 0.04), (wx + 0.03, 0.0, 1.66), mats["wood_dark"], col)

    # Prateleira simples na parede direita
    sx = room_w * 0.5 - 0.14
    create_box("Prateleira_Dir", (0.24, 1.40, 0.04), (sx, 0.0, 1.48), mats["wood_warm"], col, bevel=0.005, bevel_segs=1)
    create_box("Prateleira_Livro1", (0.14, 0.06, 0.22), (sx, -0.35, 1.61), mats["chip_red"], col)
    create_box("Prateleira_Livro2", (0.15, 0.055, 0.25), (sx, -0.28, 1.625), mats["felt"], col)
    create_box("Prateleira_Livro3", (0.13, 0.06, 0.19), (sx, -0.21, 1.595), mats["brass"], col)

    # Luminária pendente acima da mesa
    create_cylinder("Luminaria_Canopla", 0.10, 0.10, 0.04, (0, 0, room_h - 0.02), mats["brass"], col, segs=24)
    create_cylinder("Luminaria_Cabo", 0.012, 0.012, room_h - 2.08, (0, 0, 2.08 + (room_h - 2.08) * 0.5), mats["metal_dark"], col, segs=12)
    create_cylinder("Luminaria_Cupula", 0.34, 0.11, 0.22, (0, 0, 2.04), mats["lamp_shade"], col, segs=32)
    create_cylinder("Luminaria_Friso", 0.345, 0.345, 0.018, (0, 0, 1.935), mats["brass"], col, segs=32)
    create_sphere("Luminaria_Lampada", 0.075, (0, 0, 1.97), mats["bulb_glow"], col, segs=20)


def build_mesa(col, mats: Dict):
    # Base e tampo
    create_box("Mesa_Base_Tampo", (TABLE_W, TABLE_D, 0.052), (0, 0, FELT_Z - 0.026), mats["wood_dark"], col, bevel=0.009, bevel_segs=2)
    create_box("Mesa_Feltro", (FELT_W + 0.02, FELT_D + 0.02, 0.012), (0, 0, FELT_Z - 0.006), mats["felt"], col)

    # Moldura elevada em 4 barras (criando o rebaixo real da mesa)
    rim_w = (TABLE_W - FELT_W) * 0.5
    rim_d = (TABLE_D - FELT_D) * 0.5
    rim_h = 0.056
    rim_cz = RIM_TOP_Z - rim_h * 0.5
    create_box("Mesa_Borda_Fundo", (TABLE_W, rim_d, rim_h), (0, (FELT_D + rim_d) * 0.5, rim_cz), mats["wood_warm"], col, bevel=0.011, bevel_segs=3, smooth=True)
    create_box("Mesa_Borda_Frente", (TABLE_W, rim_d, rim_h), (0, -(FELT_D + rim_d) * 0.5, rim_cz), mats["wood_warm"], col, bevel=0.011, bevel_segs=3, smooth=True)
    create_box("Mesa_Borda_Esq", (rim_w, FELT_D, rim_h), (-(FELT_W + rim_w) * 0.5, 0, rim_cz), mats["wood_warm"], col, bevel=0.011, bevel_segs=3, smooth=True)
    create_box("Mesa_Borda_Dir", (rim_w, FELT_D, rim_h), ((FELT_W + rim_w) * 0.5, 0, rim_cz), mats["wood_warm"], col, bevel=0.011, bevel_segs=3, smooth=True)

    # Friso dourado sobre o feltro
    line_z = FELT_Z + 0.0005
    iw, id_ = FELT_W - 0.08, FELT_D - 0.08
    lt = 0.008
    create_box("Mesa_Friso_Fundo", (iw, lt, 0.001), (0, id_ * 0.5, line_z), mats["brass"], col)
    create_box("Mesa_Friso_Frente", (iw, lt, 0.001), (0, -id_ * 0.5, line_z), mats["brass"], col)
    create_box("Mesa_Friso_Esq", (lt, id_, 0.001), (-iw * 0.5, 0, line_z), mats["brass"], col)
    create_box("Mesa_Friso_Dir", (lt, id_, 0.001), (iw * 0.5, 0, line_z), mats["brass"], col)

    # Pés pedestal duplos e travessa central
    for side, px in (("Esq", -0.56), ("Dir", 0.56)):
        create_cylinder(f"Mesa_Pe_Col_{side}", 0.068, 0.056, 0.65, (px, 0, 0.385), mats["wood_dark"], col, segs=24)
        create_cylinder(f"Mesa_Pe_AnelTop_{side}", 0.085, 0.078, 0.036, (px, 0, 0.69), mats["brass"], col, segs=24)
        create_cylinder(f"Mesa_Pe_AnelBase_{side}", 0.11, 0.085, 0.045, (px, 0, 0.082), mats["wood_warm"], col, segs=24)
        create_box(f"Mesa_Pe_Sapata_{side}", (0.14, 0.68, 0.06), (px, 0, 0.03), mats["wood_dark"], col, bevel=0.010, bevel_segs=2)

    create_box("Mesa_Travessa", (1.12, 0.075, 0.065), (0, 0, 0.16), mats["wood_dark"], col, bevel=0.008, bevel_segs=2)


def add_chair(prefix: str, cx: float, cy: float, rot_z: float, col, mats: Dict):
    ca, sa = math.cos(rot_z), math.sin(rot_z)

    def to_world(lx: float, ly: float, lz: float) -> Tuple[float, float, float]:
        return (cx + lx * ca - ly * sa, cy + lx * sa + ly * ca, lz)

    rot = (0.0, 0.0, rot_z)
    # Assento e almofada
    create_box(f"{prefix}_Assento", (0.46, 0.44, 0.048), to_world(0, 0, 0.44), mats["wood_dark"], col, bevel=0.009, bevel_segs=2, rot=rot)
    create_box(f"{prefix}_Almofada", (0.41, 0.39, 0.034), to_world(0, 0.01, 0.478), mats["cushion"], col, bevel=0.011, bevel_segs=2, rot=rot, smooth=True)

    # 4 pernas
    for lx, ly, tag in ((-0.19, -0.18, "TE"), (0.19, -0.18, "TD"), (-0.19, 0.18, "FE"), (0.19, 0.18, "FD")):
        create_cylinder(f"{prefix}_Perna_{tag}", 0.022, 0.026, 0.425, to_world(lx, ly, 0.212), mats["wood_dark"], col, segs=16)

    # Colunas e encosto
    for lx, tag in ((-0.19, "E"), (0.19, "D")):
        create_cylinder(f"{prefix}_Poste_{tag}", 0.021, 0.023, 0.50, to_world(lx, -0.19, 0.695), mats["wood_dark"], col, segs=16)
    create_box(f"{prefix}_Encosto_Top", (0.44, 0.042, 0.22), to_world(0, -0.195, 0.84), mats["wood_warm"], col, bevel=0.009, bevel_segs=2, rot=rot)
    create_box(f"{prefix}_Encosto_Almof", (0.35, 0.028, 0.15), to_world(0, -0.178, 0.84), mats["cushion"], col, bevel=0.008, bevel_segs=2, rot=rot, smooth=True)


def build_cadeiras(col, mats: Dict):
    # Cadeira do jogador (olha +Y) e cadeira do robô (olha -Y)
    add_chair("Cadeira_Jogador", 0.0, -0.92, 0.0, col, mats)
    add_chair("Cadeira_Robo", 0.0, 0.92, math.pi, col, mats)


def build_robo(col, mats: Dict):
    """Robô dealer/oponente simples estilo CRT retrô fofo, sentado em Y=+0.92 olhando -Y."""
    ry = 0.92

    # Base pélvica e tronco
    create_box("Robo_Base", (0.30, 0.22, 0.09), (0, ry, 0.535), mats["robot_body"], col, bevel=0.018, bevel_segs=2, smooth=True)
    create_box("Robo_Tronco", (0.34, 0.23, 0.34), (0, ry, 0.745), mats["robot_body"], col, bevel=0.026, bevel_segs=3, smooth=True)
    create_box("Robo_Peito_Painel", (0.20, 0.03, 0.18), (0, ry - 0.112, 0.76), mats["metal_dark"], col, bevel=0.006, bevel_segs=1)
    create_sphere("Robo_Core_LED", 0.032, (0, ry - 0.125, 0.76), mats["robot_eye"], col, segs=20)

    # Gravata borboleta vermelha de cassino
    create_box("Robo_Gravata_E", (0.065, 0.02, 0.042), (-0.036, ry - 0.125, 0.885), mats["chip_red"], col, rot=(0, 0.22, 0), bevel=0.004, bevel_segs=1)
    create_box("Robo_Gravata_D", (0.065, 0.02, 0.042), (0.036, ry - 0.125, 0.885), mats["chip_red"], col, rot=(0, -0.22, 0), bevel=0.004, bevel_segs=1)
    create_sphere("Robo_Gravata_Centro", 0.018, (0, ry - 0.13, 0.885), mats["chip_red"], col, segs=16)

    # Pescoço e cabeça CRT arredondada
    create_cylinder("Robo_Pescoco", 0.052, 0.062, 0.08, (0, ry, 0.955), mats["metal_dark"], col, segs=20)
    create_box("Robo_Cabeca", (0.34, 0.25, 0.27), (0, ry, 1.13), mats["robot_body"], col, bevel=0.034, bevel_segs=3, smooth=True)
    create_box("Robo_Visor", (0.27, 0.028, 0.19), (0, ry - 0.122, 1.135), mats["robot_screen"], col, bevel=0.012, bevel_segs=2, smooth=True)

    # Olhos LED brilhantes e sorriso minimalista
    create_sphere("Robo_Olho_E", 0.032, (-0.062, ry - 0.136, 1.158), mats["robot_eye"], col, scale=(1.0, 0.35, 1.15), segs=20)
    create_sphere("Robo_Olho_D", 0.032, (0.062, ry - 0.136, 1.158), mats["robot_eye"], col, scale=(1.0, 0.35, 1.15), segs=20)
    create_box("Robo_Boca", (0.075, 0.012, 0.012), (0, ry - 0.136, 1.095), mats["robot_eye"], col, bevel=0.003, bevel_segs=1)

    # Orelhas laterais e antena
    for side, sx in (("E", -0.185), ("D", 0.185)):
        create_cylinder(f"Robo_Orelha_{side}", 0.045, 0.045, 0.032, (sx, ry, 1.13), mats["brass"], col, segs=20, rot=(0, math.pi * 0.5, 0))
    create_cylinder("Robo_Antena_Haste", 0.009, 0.006, 0.13, (0, ry + 0.02, 1.325), mats["metal_dark"], col, segs=12)
    create_sphere("Robo_Antena_Ponta", 0.024, (0, ry + 0.02, 1.40), mats["robot_eye"], col, segs=18)

    # Braços repousando perto da borda da mesa
    for side, sign in (("E", -1.0), ("D", 1.0)):
        shoulder = (sign * 0.215, ry - 0.01, 0.86)
        elbow = (sign * 0.275, ry - 0.16, 0.815)
        hand = (sign * 0.19, 0.60, 0.808)
        create_sphere(f"Robo_Ombro_{side}", 0.048, shoulder, mats["metal_dark"], col, segs=18)
        create_capsule_between(f"Robo_Braco_{side}", shoulder, elbow, 0.034, mats["robot_body"], col)
        create_sphere(f"Robo_Cotovelo_{side}", 0.036, elbow, mats["metal_dark"], col, segs=16)
        create_capsule_between(f"Robo_Antebraco_{side}", elbow, hand, 0.030, mats["robot_body"], col)
        create_sphere(f"Robo_Mao_{side}", 0.038, hand, mats["brass"], col, scale=(1.05, 1.15, 0.65), segs=18)


def add_chip_stack(prefix: str, cx: float, cy: float, count: int, mat_main, mat_trim, col, seed_idx: int):
    chip_r = 0.022
    chip_h = 0.0046
    for i in range(count):
        jx = math.sin(i * 1.9 + seed_idx) * 0.0014
        jy = math.cos(i * 2.3 + seed_idx) * 0.0014
        m = mat_main if i % 4 != 3 else mat_trim
        create_cylinder(f"{prefix}_{i:02d}", chip_r, chip_r, chip_h, (cx + jx, cy + jy, FELT_Z + chip_h * (i + 0.5)), m, col, segs=22)


def build_decoracao(col, mats: Dict):
    # Pilhas de fichas (jogador e robô)
    add_chip_stack("Ficha_Jog_Verm", -0.60, -0.30, 9, mats["chip_red"], mats["card_edge"], col, 1)
    add_chip_stack("Ficha_Jog_Pret", -0.54, -0.34, 7, mats["chip_black"], mats["card_edge"], col, 2)
    add_chip_stack("Ficha_Jog_Ouro", -0.66, -0.34, 6, mats["brass"], mats["chip_black"], col, 3)
    add_chip_stack("Ficha_Robo_Pret", 0.56, 0.29, 8, mats["chip_black"], mats["card_edge"], col, 4)
    add_chip_stack("Ficha_Robo_Verm", 0.62, 0.24, 5, mats["chip_red"], mats["card_edge"], col, 5)

    # Bandeja de descarte à esquerda do baralho
    dx, dy, dz = DISCARD_POS
    create_box("Descarte_Base", (0.165, 0.220, 0.008), (dx, dy, dz + 0.004), mats["wood_dark"], col, bevel=0.002, bevel_segs=1)
    create_box("Descarte_Parede_Esq", (0.010, 0.220, 0.042), (dx - 0.078, dy, dz + 0.025), mats["brass"], col, bevel=0.002, bevel_segs=1)
    create_box("Descarte_Parede_Dir", (0.010, 0.220, 0.042), (dx + 0.078, dy, dz + 0.025), mats["brass"], col, bevel=0.002, bevel_segs=1)
    create_box("Descarte_Parede_Fundo", (0.165, 0.010, 0.042), (dx, dy + 0.105, dz + 0.025), mats["brass"], col, bevel=0.002, bevel_segs=1)

    # 4 suportes inclinados para os Coringas
    tilt_rad = math.radians(JOKER_TILT_DEG)
    for i, sx in enumerate(JOKER_STAND_XS, start=1):
        create_box(f"Suporte_Coringa_Base_{i}", (0.132, 0.056, 0.014), (sx, JOKER_STAND_Y, FELT_Z + 0.007), mats["wood_dark"], col, bevel=0.003, bevel_segs=1)
        create_box(f"Suporte_Coringa_Trava_{i}", (0.128, 0.010, 0.018), (sx, JOKER_STAND_Y - 0.020, FELT_Z + 0.017), mats["brass"], col, bevel=0.002, bevel_segs=1)
        # Apoio traseiro inclinado acompanhando a carta
        back_y = JOKER_STAND_Y + 0.014
        back_z = FELT_Z + 0.045
        create_box(f"Suporte_Coringa_Apoio_{i}", (0.105, 0.008, 0.085), (sx, back_y, back_z), mats["wood_warm"], col, bevel=0.002, bevel_segs=1, rot=(-(math.pi * 0.5 - tilt_rad), 0.0, 0.0))


def build_card_and_deck(col_card, col_deck, mats: Dict):
    # Carta 3D genérica centrada em (0, 0, 0), face para +Z (em Raylib: +Y para cima)
    card_mesh = build_rounded_slab_mesh(
        "Carta_3D_Mesh",
        CARD_W,
        CARD_H,
        CARD_THICK,
        CARD_RADIUS,
        corner_segs=6,
        z_centered=True,
        mat_top=mats["card_front"],
        mat_bottom=mats["card_back"],
        mat_side=mats["card_edge"],
    )
    card_obj = bpy.data.objects.new("Carta_3D", card_mesh)
    link_obj(card_obj, col_card)

    # Pilha do baralho com base em Z = 0 (fácil escalar altura em runtime)
    deck_mesh = build_rounded_slab_mesh(
        "Baralho_Pilha_Mesh",
        CARD_W,
        CARD_H,
        DECK_HEIGHT,
        CARD_RADIUS,
        corner_segs=6,
        z_centered=False,
        mat_top=mats["card_back"],
        mat_bottom=mats["card_edge"],
        mat_side=mats["deck_side"],
    )
    deck_obj = bpy.data.objects.new("Baralho_Pilha", deck_mesh)
    link_obj(deck_obj, col_deck)
    return card_obj, deck_obj


def build_preview_only(col_prev, deck_obj, mats: Dict):
    """Coloca cartas e baralho só no .blend para visualização (não exporta)."""
    # Cópia visual do baralho na mesa
    prev_deck = deck_obj.copy()
    prev_deck.name = "Preview_Baralho"
    prev_deck.location = DECK_POS
    link_obj(prev_deck, col_prev)

    # 4 Coringas apoiados nos suportes
    tilt_rad = math.radians(JOKER_TILT_DEG)
    half_h_proj_z = (CARD_H * 0.5) * math.sin(tilt_rad)
    half_h_proj_y = (CARD_H * 0.5) * math.cos(tilt_rad)
    for jid, sx in zip(JOKER_IDS, JOKER_STAND_XS):
        img_path = CARTAS_DIR / "coringas" / f"{jid}.png"
        m_joker = make_mat(f"Mat_Prev_{jid}", (0.95, 0.95, 0.95, 1.0), roughness=0.45, image_path=img_path)
        mesh = build_rounded_slab_mesh(
            f"Prev_{jid}_Mesh", CARD_W, CARD_H, CARD_THICK, CARD_RADIUS,
            z_centered=True, mat_top=m_joker, mat_bottom=mats["card_back"], mat_side=mats["card_edge"]
        )
        obj = bpy.data.objects.new(f"Preview_{jid}", mesh)
        obj.location = (sx, JOKER_STAND_Y - 0.008 + half_h_proj_y * 0.35, FELT_Z + 0.015 + half_h_proj_z)
        obj.rotation_euler = (tilt_rad, 0.0, 0.0)
        link_obj(obj, col_prev)

    # Exemplo de 2 cartas do jogador e 2 do robô
    sample_player = [("copas", "copas_A.png"), ("espadas", "espadas_K.png")]
    for i, (pasta, arq) in enumerate(sample_player):
        x = PLAYER_HAND_CENTER[0] + (i - 0.5) * HAND_SPACING
        m = make_mat(f"Mat_Prev_{arq}", (0.95, 0.95, 0.95, 1.0), roughness=0.45, image_path=CARTAS_DIR / pasta / arq)
        mesh = build_rounded_slab_mesh(
            f"Prev_Jog_{i}_Mesh", CARD_W, CARD_H, CARD_THICK, CARD_RADIUS,
            z_centered=True, mat_top=m, mat_bottom=mats["card_back"], mat_side=mats["card_edge"]
        )
        obj = bpy.data.objects.new(f"Preview_Jogador_{i+1}", mesh)
        obj.location = (x, PLAYER_HAND_CENTER[1], PLAYER_HAND_CENTER[2])
        link_obj(obj, col_prev)

    sample_robot = [("ouros", "ouros_10.png"), None]
    for i, item in enumerate(sample_robot):
        x = ROBOT_HAND_CENTER[0] + (i - 0.5) * HAND_SPACING
        if item is not None:
            pasta, arq = item
            m = make_mat(f"Mat_Prev_R_{arq}", (0.95, 0.95, 0.95, 1.0), roughness=0.45, image_path=CARTAS_DIR / pasta / arq)
            rot = (0.0, 0.0, 0.0)
        else:
            m = mats["card_front"]
            rot = (0.0, math.pi, 0.0)  # virada para baixo
        mesh = build_rounded_slab_mesh(
            f"Prev_Robo_{i}_Mesh", CARD_W, CARD_H, CARD_THICK, CARD_RADIUS,
            z_centered=True, mat_top=m, mat_bottom=mats["card_back"], mat_side=mats["card_edge"]
        )
        obj = bpy.data.objects.new(f"Preview_Robo_{i+1}", mesh)
        obj.location = (x, ROBOT_HAND_CENTER[1], ROBOT_HAND_CENTER[2])
        obj.rotation_euler = rot
        link_obj(obj, col_prev)


def setup_lights_and_camera(col_env):
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    try:
        if scene.world.node_tree:
            bg = next((n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND"), None)
            if bg:
                bg.inputs[0].default_value = (0.055, 0.062, 0.090, 1.0)
                bg.inputs[1].default_value = 0.6
    except Exception:
        pass

    # Luz quente sobre a mesa
    key_data = bpy.data.lights.new("Luz_Mesa", type="SPOT")
    key_data.energy = 260.0
    key_data.color = (1.0, 0.90, 0.74)
    key_data.spot_size = math.radians(78.0)
    key_data.spot_blend = 0.45
    key_obj = bpy.data.objects.new("Luz_Mesa", key_data)
    key_obj.location = (0.0, -0.05, 1.92)
    key_obj.rotation_euler = (0.04, 0.0, 0.0)
    link_obj(key_obj, col_env)

    # Luz fria suave vinda da janela
    fill_data = bpy.data.lights.new("Luz_Janela", type="AREA")
    fill_data.energy = 90.0
    fill_data.color = (0.68, 0.80, 1.0)
    fill_data.size = 1.4
    fill_obj = bpy.data.objects.new("Luz_Janela", fill_data)
    fill_obj.location = (-2.65, 0.1, 1.66)
    fill_obj.rotation_euler = (math.radians(90.0), 0.0, math.radians(-90.0))
    link_obj(fill_obj, col_env)

    # Câmera sentada do jogador
    cam_data = bpy.data.cameras.new("Camera_Jogador")
    cam_data.lens = 30.0
    cam_obj = bpy.data.objects.new("Camera_Jogador", cam_data)
    cam_obj.location = (0.0, -1.32, 1.48)
    direction = Vector((0.0, 0.05, 0.82)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    link_obj(cam_obj, col_env)
    scene.camera = cam_obj


def export_glb(objs: Iterable, filepath: Path) -> None:
    obj_list = list(objs)
    if not obj_list:
        print(f"Aviso: nada para exportar em {filepath.name}")
        return

    for o in bpy.data.objects:
        o.select_set(False)
    for o in obj_list:
        o.hide_viewport = False
        o.select_set(True)
    bpy.context.view_layer.objects.active = obj_list[0]

    # Filtra apenas kwargs suportados pela versão do Blender instalada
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

    joker_slots = []
    for jid, sx in zip(JOKER_IDS, JOKER_STAND_XS):
        pos_bl = (sx, JOKER_STAND_Y - 0.008 + half_h_proj_y * 0.35, FELT_Z + 0.015 + half_h_proj_z)
        joker_slots.append({
            "id": jid,
            "posicao_raylib": bl_to_rl(*pos_bl),
            "rotacao_x_graus": JOKER_TILT_DEG,
        })

    layout = {
        "sistema_coordenadas": "Raylib / glTF Y-up (metros)",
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
            "mao_jogador_centro_raylib": bl_to_rl(*PLAYER_HAND_CENTER),
            "mao_robo_centro_raylib": bl_to_rl(*ROBOT_HAND_CENTER),
            "coringas": joker_slots,
        },
        "cameras": {
            "mesa": {
                "posicao": bl_to_rl(0.0, -1.32, 1.48),
                "alvo": bl_to_rl(0.0, 0.05, 0.80),
                "fov": 45.0,
            },
            "robo": {
                "posicao": bl_to_rl(0.0, -1.18, 1.32),
                "alvo": bl_to_rl(0.0, 0.90, 1.12),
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

    # Materiais
    back_png = CARTAS_DIR / "versos" / "verso_01.png"
    mats = {
        "wood_floor_a": make_mat("Mat_Piso_A", (0.23, 0.14, 0.08, 1.0), roughness=0.58),
        "wood_floor_b": make_mat("Mat_Piso_B", (0.19, 0.115, 0.068, 1.0), roughness=0.62),
        "wood_dark": make_mat("Mat_Madeira_Escura", (0.16, 0.09, 0.05, 1.0), roughness=0.42),
        "wood_warm": make_mat("Mat_Madeira_Quente", (0.31, 0.17, 0.09, 1.0), roughness=0.38),
        "felt": make_mat("Mat_Feltro", (0.045, 0.24, 0.145, 1.0), roughness=0.88),
        "rug": make_mat("Mat_Tapete", (0.28, 0.065, 0.075, 1.0), roughness=0.92),
        "wall": make_mat("Mat_Parede", (0.24, 0.22, 0.20, 1.0), roughness=0.85),
        "ceiling": make_mat("Mat_Teto", (0.16, 0.15, 0.14, 1.0), roughness=0.90),
        "brass": make_mat("Mat_Latao", (0.76, 0.57, 0.22, 1.0), roughness=0.28, metallic=0.88),
        "metal_dark": make_mat("Mat_Metal_Escuro", (0.14, 0.15, 0.17, 1.0), roughness=0.38, metallic=0.80),
        "cushion": make_mat("Mat_Almofada", (0.36, 0.085, 0.09, 1.0), roughness=0.75),
        "art_red": make_mat("Mat_Quadro_Verm", (0.36, 0.10, 0.09, 1.0), roughness=0.70),
        "art_slate": make_mat("Mat_Quadro_Azul", (0.10, 0.17, 0.22, 1.0), roughness=0.70),
        "lamp_shade": make_mat("Mat_Cupula", (0.08, 0.26, 0.18, 1.0), roughness=0.32),
        "bulb_glow": make_mat("Mat_Lampada", (1.0, 0.92, 0.72, 1.0), roughness=0.15, emission=(1.0, 0.88, 0.65, 1.0), emission_strength=6.0),
        "window_glow": make_mat("Mat_Janela", (0.24, 0.34, 0.52, 1.0), roughness=0.12, emission=(0.24, 0.36, 0.58, 1.0), emission_strength=1.8),
        "robot_body": make_mat("Mat_Robo_Corpo", (0.72, 0.74, 0.76, 1.0), roughness=0.35, metallic=0.45),
        "robot_screen": make_mat("Mat_Robo_Tela", (0.04, 0.06, 0.08, 1.0), roughness=0.12),
        "robot_eye": make_mat("Mat_Robo_LED", (0.18, 0.92, 1.0, 1.0), roughness=0.10, emission=(0.15, 0.90, 1.0, 1.0), emission_strength=4.5),
        "chip_red": make_mat("Mat_Ficha_Verm", (0.74, 0.10, 0.12, 1.0), roughness=0.40),
        "chip_black": make_mat("Mat_Ficha_Pret", (0.09, 0.09, 0.10, 1.0), roughness=0.40),
        "card_front": make_mat("Mat_Carta_Frente", (0.96, 0.95, 0.93, 1.0), roughness=0.42),
        "card_back": make_mat("Mat_Carta_Verso", (0.95, 0.95, 0.95, 1.0), roughness=0.42, image_path=back_png),
        "card_edge": make_mat("Mat_Carta_Borda", (0.93, 0.92, 0.89, 1.0), roughness=0.55),
        "deck_side": make_mat("Mat_Baralho_Lado", (0.87, 0.85, 0.81, 1.0), roughness=0.65),
    }

    # Coleções modulares
    col_sala = get_or_create_collection("Sala")
    col_mesa = get_or_create_collection("Mesa")
    col_cadeiras = get_or_create_collection("Cadeiras")
    col_robo = get_or_create_collection("Robo")
    col_deco = get_or_create_collection("Decoracao")
    col_carta = get_or_create_collection("Carta_3D")
    col_baralho = get_or_create_collection("Baralho_Pilha")
    col_prev = get_or_create_collection("Preview_Only")
    col_env = get_or_create_collection("Ambiente")

    build_sala(col_sala, mats)
    build_mesa(col_mesa, mats)
    build_cadeiras(col_cadeiras, mats)
    build_robo(col_robo, mats)
    build_decoracao(col_deco, mats)
    card_obj, deck_obj = build_card_and_deck(col_carta, col_baralho, mats)
    build_preview_only(col_prev, deck_obj, mats)
    setup_lights_and_camera(col_env)

    # Exporta cada módulo separado
    export_glb(col_sala.objects, out_dir / "sala.glb")
    export_glb(col_mesa.objects, out_dir / "mesa.glb")
    export_glb(col_cadeiras.objects, out_dir / "cadeiras.glb")
    export_glb(col_robo.objects, out_dir / "robo_oponente.glb")
    export_glb(col_deco.objects, out_dir / "decoracao.glb")
    export_glb([card_obj], out_dir / "carta_3d.glb")
    export_glb([deck_obj], out_dir / "baralho_pilha.glb")

    write_layout_json(out_dir)

    # Esconde os templates originais (0,0,0) dentro do .blend para não atravessar o chão no preview
    card_obj.hide_viewport = True
    deck_obj.hide_viewport = True
    card_obj.hide_render = True
    deck_obj.hide_render = True

    blend_path = out_dir / "cena_blackjack.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    print(f"Cena salva em: {blend_path}")


if __name__ == "__main__":
    main()