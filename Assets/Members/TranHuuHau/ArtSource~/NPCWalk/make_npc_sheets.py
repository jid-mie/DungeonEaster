"""Tách nền đen của sheet đi bộ NPC (7 cột; hàng 1 đi xuống, hàng 2 đi lên, hàng 3 đi ngang nhìn TRÁI),
canh chân thẳng hàng, xếp lại thành sprite sheet đều ô và ghi sẵn file .meta (đã cắt frame) cho Unity.

Cách dùng (chạy từ thư mục gốc project, cần Python + Pillow + numpy):
  python "Assets/Members/TranHuuHau/ArtSource~/NPCWalk/make_npc_sheets.py" "Assets/Members/TranHuuHau/ArtSource~/NPCWalk" "Assets/Members/TranHuuHau/Resources/NPCWalk" "<thư mục xem trước>"

Thêm nhân vật mới: đặt <Key>.webp (hoặc .png) vào thư mục này rồi thêm 1 dòng vào SHEETS
(Key phải trùng tên sprite đứng Customer_<Key>_idle, kèm chiều cao px của sprite đứng đó).
"""
import sys, os, hashlib, uuid
import numpy as np
from PIL import Image
from collections import deque


def label(mask):
    """4-connected component labelling (replacement for scipy.ndimage.label)."""
    h, w = mask.shape
    labels = np.zeros((h, w), dtype=np.int32)
    n = 0
    for sy, sx in zip(*np.nonzero(mask)):
        if labels[sy, sx]:
            continue
        n += 1
        labels[sy, sx] = n
        q = deque([(sy, sx)])
        while q:
            y, x = q.popleft()
            for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not labels[ny, nx]:
                    labels[ny, nx] = n
                    q.append((ny, nx))
    return labels, n

SRC = sys.argv[1]
OUT = sys.argv[2]
PREVIEW = sys.argv[3]
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREVIEW, exist_ok=True)

# file index -> (character key, idle sprite height in px @100ppu)
SHEETS = {
    'Farmer': 344,
    'Adventurer': 332,
    'Merchant': 319,
    'Traveler': 327,
    'Villager': 315,
    # 'OldLady': 311,   # bỏ comment khi có OldLady.webp
}
ROW_NAMES = ['Down', 'Up', 'Side']
COLS = 7
BG_THRESHOLD = 32      # max(rgb) below this and connected to the border = background
PAD = 3


def remove_background(rgb):
    dark = rgb.max(axis=2) < BG_THRESHOLD
    labels, _ = label(dark)
    border = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))) - {0}
    bg = np.isin(labels, list(border))
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    # drop tiny specks (compression noise / watermark crumbs)
    fg_labels, n = label(alpha > 0)
    if n:
        sizes = np.bincount(fg_labels.ravel())
        small = np.nonzero(sizes < 60)[0]
        small = small[small != 0]
        alpha[np.isin(fg_labels, small)] = 0
    return alpha


def runs(mask_1d, min_len):
    out, start = [], None
    for i, v in enumerate(mask_1d):
        if v and start is None:
            start = i
        elif not v and start is not None:
            out.append([start, i]); start = None
    if start is not None:
        out.append([start, len(mask_1d)])
    merged = []
    for r in out:
        if merged and r[0] - merged[-1][1] < 12:
            merged[-1][1] = r[1]
        else:
            merged.append(r)
    return [r for r in merged if r[1] - r[0] >= min_len]


def stable_id(text):
    return int.from_bytes(hashlib.md5(text.encode()).digest()[:8], 'little', signed=True)


def build(key, idle_h):
    src = next(os.path.join(SRC, key + ext) for ext in ('.webp', '.png') if os.path.exists(os.path.join(SRC, key + ext)))
    img = Image.open(src).convert('RGB')
    rgb = np.array(img)
    alpha = remove_background(rgb)
    rgba = np.dstack([rgb, alpha])
    h, w = alpha.shape

    row_runs = runs((alpha > 0).any(axis=1), 80)[:3]   # Down, Up, Side (row 4 is a duplicate side row)
    assert len(row_runs) == 3, (key, row_runs)
    col_w = w / COLS

    # Gom theo khối liền (component) và gán vào ô theo trọng tâm, để kiếm/vật chồi sang ô bên không bị cắt vụn
    comp, n = label(alpha > 0)
    cells = {}
    for idx in range(1, n + 1):
        ys, xs = np.nonzero(comp == idx)
        cy, cx = ys.mean(), xs.mean()
        r = next((k for k, (y0, y1) in enumerate(row_runs) if y0 - 10 <= cy <= y1 + 10), None)
        if r is None:
            continue
        c = min(COLS - 1, int(cx // col_w))
        cells.setdefault((r, c), []).append(idx)

    frames = []  # [row][col] -> RGBA crop (chỉ chứa pixel của nhân vật trong ô đó)
    for r in range(3):
        row = []
        for c in range(COLS):
            ids = cells.get((r, c))
            assert ids, (key, r, c)
            m = np.isin(comp, ids)
            ys, xs = np.nonzero(m)
            y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
            crop = rgba[y0:y1, x0:x1].copy()
            crop[..., 3] = np.where(m[y0:y1, x0:x1], crop[..., 3], 0)
            row.append(crop)
        frames.append(row)

    # Chuẩn hoá: hàng Up / Side cùng chiều cao trung vị với hàng Down để không to nhỏ khi đổi hướng
    ref_h = float(np.median([f.shape[0] for f in frames[0]]))
    for r in (1, 2):
        row_h = float(np.median([f.shape[0] for f in frames[r]]))
        k = ref_h / row_h
        if abs(k - 1) > 0.04:
            frames[r] = [np.array(Image.fromarray(f).resize((max(1, round(f.shape[1] * k)), max(1, round(f.shape[0] * k))), Image.LANCZOS)) for f in frames[r]]
        print(f'  row {ROW_NAMES[r]}: median h {row_h:.0f} -> scale {k:.3f}')

    def com_x(f):
        a = f[..., 3].astype(float)
        return (a.sum(0) * np.arange(f.shape[1])).sum() / max(1.0, a.sum())

    half_w = max(max(com_x(f), f.shape[1] - com_x(f)) for row in frames for f in row)
    cell_w = int(np.ceil(half_w)) * 2 + PAD * 2
    cell_h = max(f.shape[0] for row in frames for f in row) + PAD * 2
    sheet = np.zeros((cell_h * 3, cell_w * COLS, 4), dtype=np.uint8)
    rects = []
    for r, row in enumerate(frames):
        for c, f in enumerate(row):
            fh, fw = f.shape[:2]
            ox = c * cell_w + int(round(cell_w / 2 - com_x(f)))   # canh giữa theo trọng tâm thân người
            oy = r * cell_h + cell_h - PAD - fh                    # chân cùng 1 đường đáy ở mọi ô
            sheet[oy:oy + fh, ox:ox + fw] = f
            rects.append((f'NPC_{key}_Walk_{ROW_NAMES[r]}_{c}', c * cell_w, sheet.shape[0] - (r + 1) * cell_h, cell_w, cell_h))

    # Scale so the standing (Down_0) height matches the current idle sprite in game units
    down0_h = ref_h
    ppu = round(down0_h / (idle_h / 100.0), 2)

    name = f'NPC_{key}_Walk_Sheet'
    png_path = os.path.join(OUT, name + '.png')
    Image.fromarray(sheet).save(png_path)
    write_meta(png_path, name, rects, ppu, PAD / cell_h)

    # preview on a mid-grey background, 2x
    prev = Image.new('RGBA', (sheet.shape[1], sheet.shape[0]), (120, 140, 120, 255))
    prev.alpha_composite(Image.fromarray(sheet))
    prev = prev.resize((prev.width * 2 // 3, prev.height * 2 // 3), Image.NEAREST)
    prev.save(os.path.join(PREVIEW, name + '_preview.png'))
    print(f'{name}: cell {cell_w}x{cell_h}, sheet {sheet.shape[1]}x{sheet.shape[0]}, ppu {ppu}, rows {row_runs}')


def write_meta(png_path, name, rects, ppu, pivot_y):
    guid = hashlib.md5(('DungeonEaster/' + name).encode()).hexdigest()
    sprites, table = [], []
    for (sname, x, y, sw, sh) in rects:
        iid = stable_id(sname)
        sid = uuid.UUID(hashlib.md5(('sprite/' + sname).encode()).hexdigest()).hex
        sprites.append(f'''    - serializedVersion: 2
      name: {sname}
      rect:
        serializedVersion: 2
        x: {x}
        y: {y}
        width: {sw}
        height: {sh}
      alignment: 9
      pivot: {{x: 0.5, y: {pivot_y:.5f}}}
      border: {{x: 0, y: 0, z: 0, w: 0}}
      outline: []
      physicsShape: []
      tessellationDetail: -1
      bones: []
      spriteID: {sid}
      internalID: {iid}
      vertices: []
      indices:
      edges: []
      weights: []''')
        table.append(f'      {sname}: {iid}')

    meta = f'''fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 2
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 9
  spritePivot: {{x: 0.5, y: {pivot_y:.5f}}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: Standalone
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites:
{chr(10).join(sprites)}
    outline: []
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable:
{chr(10).join(table)}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
'''
    with open(png_path + '.meta', 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(meta)


for key, idle_h in SHEETS.items():
    build(key, idle_h)
