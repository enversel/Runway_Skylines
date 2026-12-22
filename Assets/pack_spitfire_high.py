"""Export the approved master .blend into the game's high-detail render resource.
Run: blender -b Spitfire_MkIa_Master.blend --disable-autoexec --python Assets/pack_spitfire_high.py -- /path/SpitfireHigh.bytes
Only visible aircraft art, no photo stage, camera or simulation data is exported.
"""
import bpy
from mathutils import Vector
from pathlib import Path
from PIL import Image
from io import BytesIO
import gzip
import math
import struct
import sys

ROOT = bpy.data.objects["RS_Spitfire_MkIa"]
PROP = bpy.data.objects["Propeller | local Y"]
root_inv = ROOT.matrix_world.inverted()
prop_offset = root_inv @ PROP.matrix_world.translation

# The source paint images contain the approved insignia and panel detail.
# Use one atlas, with a gutter between tiles and swatches for plain materials.
TILE, GUTTER = 1024, 8
W, H = 4096, 3072
atlas = Image.new("RGB", (W, H), (105, 110, 95))
placements = {}
mats = sorted((m for m in bpy.data.materials if m.use_nodes), key=lambda m:m.name)
paint_mats = [m for m in mats if any(n.type=="TEX_IMAGE" and n.image and not n.image.name.endswith("_height.png") for n in m.node_tree.nodes)]
plain_mats = [m for m in mats if m not in paint_mats]
assert len(paint_mats) <= 11

for i, mat in enumerate(paint_mats):
    node = next(n for n in mat.node_tree.nodes if n.type=="TEX_IMAGE" and n.image and not n.image.name.endswith("_height.png"))
    assert node.image.packed_file
    image = Image.open(BytesIO(bytes(node.image.packed_file.data))).convert("RGB")
    # UV mapping retains the source aspect ratio in model space.
    extent = TILE - 2*GUTTER
    image = image.resize((extent,extent),Image.Resampling.LANCZOS)
    x0, y0 = (i%4)*TILE, (i//4)*TILE
    atlas.paste(image,(x0+GUTTER,y0+GUTTER))
    # Duplicate edge pixels; this suppresses cross-tile filtering near UV borders.
    atlas.paste(image.crop((0,0,1,extent)).resize((GUTTER,extent)),(x0,y0+GUTTER))
    atlas.paste(image.crop((extent-1,0,extent,extent)).resize((GUTTER,extent)),(x0+TILE-GUTTER,y0+GUTTER))
    strip = atlas.crop((x0,y0+GUTTER,x0+TILE,y0+GUTTER+1))
    atlas.paste(strip.resize((TILE,GUTTER)),(x0,y0))
    strip = atlas.crop((x0,y0+TILE-GUTTER-1,x0+TILE,y0+TILE-GUTTER))
    atlas.paste(strip.resize((TILE,GUTTER)),(x0,y0+TILE-GUTTER))
    placements[mat.name]=(x0+GUTTER+.5,y0+GUTTER+.5,extent-1,extent-1)

def srgb(x):
    x=max(0,min(1,x))
    return int(round(255*(12.92*x if x<=0.0031308 else 1.055*x**(1/2.4)-.055)))

# Last tile is dedicated to plain material colors, taken from source Principled BSDF.
x0,y0=3*TILE,2*TILE
for i,mat in enumerate(plain_mats):
    color=mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value
    rgb=tuple(srgb(x) for x in color[:3])
    x,y=x0+(i%8)*128,y0+(i//8)*128
    atlas.paste(rgb,(x,y,x+128,y+128))
    placements[mat.name]=(x+64,y+64,0,0)
placements["__default"]=(W-64,H-64,0,0)

def uv_for(material, uv):
    x,y,w,h=placements.get(material,placements["__default"])
    u,v=uv
    u=max(0,min(1,u));v=max(0,min(1,v))
    # Blender and Unity UV origins are both bottom-left; PIL pixels are top-left.
    return ((x+w*u)/W, 1-(y+h*(1-v))/H)

def unity(v):
    # Equivalent to Blender's glTF axis conversion followed by X reflection.
    return (-v.x,v.z,-v.y)

groups={k:[] for k in ("Spitfire","Propeller","Gear_L","Gear_R")}
depsgraph=bpy.context.evaluated_depsgraph_get()
for collection in bpy.data.collections:
    if collection.name.startswith("08"):continue
    for index,obj in enumerate(collection.objects):
        if obj.type not in {"MESH","CURVE","FONT"} or obj.hide_render:
            continue
        key="Spitfire"
        if collection.name.startswith("02"):
            key="Propeller"
        elif collection.name.startswith("07"):
            # The approved source's two gear sets start at Dunlop and Dunlop.001;
            # the fixed wheel-well parts stay visible when the gear is hidden.
            if obj.name.startswith(("Wheel well liner","Well surround","Well rib")):
                key="Spitfire"
            else:
                names=[o.name for o in collection.objects]
                assert names[0]=="Dunlop" and "Dunlop.001" in names
                key="Gear_L" if index<names.index("Dunlop.001") else "Gear_R"
        groups[key].append(obj)

png=BytesIO()
atlas.save(png,format="PNG",optimize=True)

out=Path(sys.argv[sys.argv.index("--")+1])
with out.open("wb") as compressed, gzip.GzipFile(fileobj=compressed,mode="wb",mtime=0,compresslevel=6) as f:
    # RSM2 extends RSM1 with UInt32 indices so evaluated master geometry fits.
    f.write(struct.pack("<4sI",b"RSM2",len(png.getvalue())))
    f.write(png.getvalue())
    for name,objects in groups.items():
        origin=prop_offset if name=="Propeller" else Vector((0,0,0))
        dedup={};vertices=[];indices=[]
        for obj in objects:
            evaluated=obj.evaluated_get(depsgraph)
            mesh=evaluated.to_mesh(preserve_all_data_layers=True,depsgraph=depsgraph)
            try:
                mesh.calc_loop_triangles()
                transform=root_inv @ evaluated.matrix_world
                normal_transform=transform.to_3x3().inverted_safe().transposed()
                uv_data=mesh.uv_layers.active.data if mesh.uv_layers.active else None
                normals=mesh.corner_normals
                for tri in mesh.loop_triangles:
                    material=mesh.materials[tri.material_index] if tri.material_index < len(mesh.materials) else None
                    matname=material.name if material else "__default"
                    tri_idx=[]
                    for li in tri.loops:
                        vert=mesh.vertices[mesh.loops[li].vertex_index]
                        p=unity(transform @ vert.co-origin)
                        n=unity((normal_transform @ normals[li].vector).normalized())
                        uv=uv_for(matname, tuple(uv_data[li].uv) if uv_data else (.5,.5))
                        data=tuple(p)+tuple(n)+tuple(uv)
                        # Deduplicate matching position, split normals and material UV seams.
                        packed=struct.pack("<8f",*data)
                        idx=dedup.get(packed)
                        if idx is None:
                            idx=len(vertices); dedup[packed]=idx; vertices.append(packed)
                        tri_idx.append(idx)
                    # X reflection changes handedness; negative object transforms also do.
                    if transform.to_3x3().determinant()>=0:
                        indices.extend((tri_idx[0],tri_idx[2],tri_idx[1]))
                    else:
                        indices.extend(tri_idx)
            finally:
                evaluated.to_mesh_clear()
        assert vertices and indices and len(indices)%3==0
        assert max(indices)<len(vertices)
        f.write(struct.pack("<3fII",*unity(origin),len(vertices),len(indices)))
        for v in vertices:f.write(v)
        f.write(struct.pack("<%dI"%len(indices),*indices))
        print(name,"objects",len(objects),"vertices",len(vertices),"triangles",len(indices)//3,"offset",unity(origin))
print("ATLAS",atlas.size,"PNG bytes",len(png.getvalue()),"packed bytes",out.stat().st_size)
