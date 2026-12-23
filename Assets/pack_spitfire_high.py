"""Export the approved master .blend into the game's high-detail render resource.
Run: blender -b Spitfire_MkIa_Master.blend --disable-autoexec --python Assets/pack_spitfire_high.py -- /path/SpitfireHigh.bytes
Only visible aircraft art, no photo stage, camera or simulation data is exported.
"""
import bpy
from mathutils import Vector
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFont
from io import BytesIO
import gzip
import math
import struct
import sys

# The master hides the extended gear collection in flight. Its hidden objects
# otherwise have stale world matrices and cast stray shadows ahead of the spinner.
for collection in bpy.data.collections:
    if collection.name.startswith("07"):
        collection.hide_viewport = False
bpy.context.view_layer.update()

ROOT = bpy.data.objects["RS_Spitfire_MkIa"]
PROP = bpy.data.objects["Propeller | local Y"]
root_inv = ROOT.matrix_world.inverted()
prop_offset = root_inv @ PROP.matrix_world.translation

# The source paint images contain the approved insignia and panel detail.
# Use one atlas, with a gutter between tiles and swatches for plain materials.
TILE, GUTTER = 1024, 8
W, H = 4096, 3072
atlas = Image.new("RGB", (W, H), (105, 110, 95))
# Half-resolution linear HDRP mask. R metal, G occlusion, B detail, A smoothness.
mask = Image.new("RGBA", (W//2, H//2), (0, 255, 0, 65))
placements = {}
mats = sorted((m for m in bpy.data.materials if m.use_nodes), key=lambda m:m.name)
paint_mats = [m for m in mats if any(n.type=="TEX_IMAGE" and n.image and not n.image.name.endswith("_height.png") for n in m.node_tree.nodes)]
plain_mats = [m for m in mats if m not in paint_mats]
assert len(paint_mats) <= 10

def pad_tile(tile, gutter):
    # Duplicate the outer rows/columns to avoid color and mask bleed between UV islands.
    size = tile.width + 2*gutter
    padded = Image.new(tile.mode, (size, size))
    padded.paste(tile, (gutter, gutter))
    for edge, dest in ((0, 0), (tile.width-1, size-gutter)):
        strip = tile.crop((edge, 0, edge+1, tile.height))
        padded.paste(strip.resize((gutter, tile.height)), (dest, gutter))
    for edge, dest in ((gutter, 0), (size-gutter-1, size-gutter)):
        strip = padded.crop((0, edge, size, edge+1))
        padded.paste(strip.resize((size, gutter)), (0, dest))
    return padded

for i, mat in enumerate(paint_mats):
    node = next(n for n in mat.node_tree.nodes if n.type=="TEX_IMAGE" and n.image and not n.image.name.endswith("_height.png"))
    assert node.image.packed_file
    image = Image.open(BytesIO(bytes(node.image.packed_file.data))).convert("RGB")
    # UV mapping retains the source aspect ratio in model space.
    extent = TILE - 2*GUTTER
    image = image.resize((extent,extent),Image.Resampling.LANCZOS)
    x0, y0 = (i%4)*TILE, (i//4)*TILE
    atlas.paste(pad_tile(image, GUTTER), (x0,y0))
    # Keep the camouflage dielectric. Modulate its satin finish with the original
    # panel relief and paint tones. Extend all channels over the atlas gutters.
    height = bpy.data.images[mat.name + "_height.png"]
    relief = Image.open(BytesIO(bytes(height.packed_file.data))).convert("L")
    relief = relief.resize((extent//2, extent//2), Image.Resampling.LANCZOS)
    tone = image.convert("L").resize(relief.size, Image.Resampling.LANCZOS)
    smooth = Image.eval(relief, lambda h: min(68, max(30, 56 + (h-128)*.55)))
    smooth = ImageChops.add(smooth, tone.point(lambda t: min(24, t*.12)))
    occlusion = relief.point(lambda h: min(255, 255 + (h-128)*.95))
    zero = Image.new("L", relief.size, 0)
    tile = Image.merge("RGBA", (zero, occlusion, zero, smooth))
    mask.paste(pad_tile(tile, GUTTER//2), (x0//2,y0//2))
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
    inputs = mat.node_tree.nodes["Principled BSDF"].inputs
    metallic = inputs["Metallic"].default_value
    smoothness = 1 - inputs["Roughness"].default_value
    if metallic < .5:
        metallic = 0
        smoothness = min(smoothness, .28 if not mat.name.startswith("Lens") else .85)
    mask.paste((round(255*metallic), 255, 0, round(255*smoothness)),
               (x//2, y//2, x//2+64, y//2+64))
    placements[mat.name]=(x+64,y+64,0,0)
placements["__default"]=(W-64,H-64,0,0)

# Use the spare eleventh tile for readable instrument faces. Project onto the
# actual gauge cylinders in pilot view, keeping a border around every dial.
def instrument_faces():
    ink = (245,238,203)
    small = ImageFont.load_default(size=18)
    label = ImageFont.load_default(size=24)
    for i,(title, low, high) in enumerate((
            ("BANK",-180,180), ("VSI",-50,50), ("PWR",0,110),
            ("ALT",0,1000), ("KM/H",0,700), ("",0,10))):
        dial = Image.new("RGB",(320,320),(17,23,21))
        pen = ImageDraw.Draw(dial)
        def polar(radius):
            return (160+radius*math.cos(a),160-radius*math.sin(a))
        for tick in range(41):
            a = math.radians(230-7*tick)
            major = tick % 5 == 0
            pen.line([polar(121 if major else 130),polar(141)], fill=ink, width=5 if major else 2)
            if tick % 10 == 0:
                value = round(low+(high-low)*tick/40)
                pen.text(polar(97),str(value),font=small,anchor="mm",fill=ink)
        pen.text((160,213),title,font=label,anchor="mm",fill=ink)
        pen.ellipse((151,151,169,169), fill=(142,135,104))
        atlas.paste(dial,(2048+320*(i%3),2048+320*(i//3)))

instrument_faces()

def gauge_uv(p):
    col = round((.2-p[0])*10)
    row = round(p[1]*10)
    slot = col if row == 2 else 5
    u = 2048+320*(slot%3)+160+(p[0]-(.2-.1*col))*4200
    v = 2048+320*(slot//3)+160-(p[1]-.1*row)*4200
    return (u/W,1-v/H)

def uv_for(material, uv):
    x,y,w,h=placements.get(material,placements["__default"])
    u,v=uv
    u=max(0,min(1,u));v=max(0,min(1,v))
    # Blender and Unity UV origins are both bottom-left; PIL pixels are top-left.
    return ((x+w*u)/W, 1-(y+h*(1-v))/H)

def unity(v):
    # Equivalent to Blender's glTF axis conversion followed by X reflection.
    return (-v.x,v.z,-v.y)

# RSM4. Pivot coordinates in Unity aircraft space. All offsets are absolute
# relative to the airframe, even for the wheels that are parented to struts at load.
spinner = unity(prop_offset)
pivots = {
    "Body": (0,0,0), "Spinner": spinner, "StrutL": (.70,-.60,.18),
    "StrutR": (-.70,-.60,.18), "Glazing": (0,0,0),
    "WheelL": (.827,-1.651,.394), "WheelR": (-.827,-1.651,.394),
    "TailWheel": (0,-.650,-5.864), "Blades": spinner,
    "Elevator": (0,.103,-5.725), "Rudder": (0,0,-5.98),
    "FlapL": (.66,-.723,-1.11), "FlapR": (-.66,-.723,-1.11),
}
for i in range(5):
    pivots["Needle"+str(i)] = (.2-.1*i,.2,-1.034)
groups = {k: [] for k in pivots}

def clip(poly, distance):
    # Plane clipping interpolates split normals and paint UVs at the hinge.
    result = []
    for a,b in zip(poly[-1:]+poly[:-1],poly):
        da,db = distance(a),distance(b)
        if da*db < 0:
            t = da/(da-db)
            v = tuple(x+(y-x)*t for x,y in zip(a,b))
            result.append(v[:3]+tuple(Vector(v[3:6]).normalized())+v[6:])
        if db >= 0:
            result.append(b)
    return result

def partition(key, obj, mat, poly):
    if obj.name.startswith(("Tailplane and elevator","Fin and early rudder")):
        part = "Elevator" if obj.name.startswith("Tailplane") else "Rudder"
        hinge = pivots[part][2]
        yield "Body", clip(poly, lambda v: v[2]-hinge)
        yield part, clip(poly, lambda v: hinge-v[2])
        return
    yield key, poly
    # Split flaps hinge down from the underside, leaving the upper wing intact.
    if obj.name.startswith("A wing") and mat.startswith("lower"):
        side = 1 if sum(v[0] for v in poly)>0 else -1
        panel = clip(poly, lambda v: side*v[0]-.66)
        panel = clip(panel, lambda v: 2.68-side*v[0])
        panel = clip(panel, lambda v: -1.11-v[2])
        # Small skin clearance. Back faces give the deployed flap an inner surface.
        panel = [(v[0],v[1]-.006,*v[2:]) for v in panel]
        flap = "FlapL" if side>0 else "FlapR"
        yield flap, panel
        yield flap, [(*v[:3], *(-x for x in v[3:6]), *uv_for("Grey green primer",(.5,.5))) for v in reversed(panel)]

depsgraph=bpy.context.evaluated_depsgraph_get()
for collection in bpy.data.collections:
    if collection.name.startswith("08"):continue
    for index,obj in enumerate(collection.objects):
        if obj.type not in {"MESH","CURVE","FONT"} or obj.hide_render:
            continue
        key="Body"
        if collection.name.startswith("02"):
            key="Blades" if obj.name.startswith(("Hamilton profile","Maker mark")) else "Spinner"
        elif collection.name.startswith("06") and not obj.name.startswith(("Castor","Yoke")):
            key="TailWheel"
        elif obj.name.startswith("Needle") and min(p[2] for p in obj.bound_box) > .15:
            key="Needle"+str(round((min(p[0] for p in obj.bound_box)+.2)*10))
        elif collection.name.startswith("04") and any(m.name == "Acrylic" for m in obj.material_slots):
            assert all(m.name == "Acrylic" for m in obj.material_slots)
            key="Glazing"
        elif collection.name.startswith("07"):
            # The approved source's two gear sets start at Dunlop and Dunlop.001;
            # the fixed wheel-well parts stay visible when the gear is hidden.
            if obj.name.startswith(("Wheel well liner","Well surround","Well rib")):
                key="Body"
            else:
                names=[o.name for o in collection.objects]
                assert names[0]=="Dunlop" and "Dunlop.001" in names
                side = "L" if index<names.index("Dunlop.001") else "R"
                wheel = obj.name.startswith(("Dunlop","Wheel rim","Sidewall","Rim bead","Hub","Aperture","Stud"))
                key=("Wheel" if wheel else "Strut")+side
        groups[key].append(obj)

png=BytesIO()
atlas.save(png,format="PNG",optimize=True)

mask_png = BytesIO()
mask.save(mask_png, format="PNG")
out=Path(sys.argv[sys.argv.index("--")+1])
with out.open("wb") as compressed, gzip.GzipFile(fileobj=compressed,mode="wb",mtime=0,compresslevel=6) as f:
    f.write(struct.pack("<4sI",b"RSM4",len(png.getvalue())))
    f.write(png.getvalue())
    f.write(struct.pack("<I",len(mask_png.getvalue())))
    f.write(mask_png.getvalue())
    parts = {k: ({},[],[]) for k in pivots}
    for name,objects in groups.items():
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
                    poly=[]
                    for li in tri.loops:
                        vert=mesh.vertices[mesh.loops[li].vertex_index]
                        p=unity(transform @ vert.co)
                        n=unity((normal_transform @ normals[li].vector).normalized())
                        uv=uv_for(matname, tuple(uv_data[li].uv) if uv_data else (.5,.5))
                        if obj.name.split(".")[0] == "Face":
                            uv = gauge_uv(p)
                        poly.append((*p,*n,*uv))
                    if transform.to_3x3().determinant()>=0:
                        poly.reverse()
                    for part, polygon in partition(name, obj, matname, poly):
                        if len(polygon)<3: continue
                        dedup,vertices,indices=parts[part]
                        x,y,z=pivots[part]
                        face=[]
                        for v in polygon:
                            packed=struct.pack("<8f",v[0]-x,v[1]-y,v[2]-z,*v[3:])
                            if packed not in dedup:
                                dedup[packed]=len(vertices)
                                vertices.append(packed)
                            face.append(dedup[packed])
                        for j in range(2,len(face)):
                            indices.extend((face[0],face[j-1],face[j]))
            finally:
                evaluated.to_mesh_clear()
    for name,(_,vertices,indices) in parts.items():
        origin=pivots[name]
        assert vertices and indices and len(indices)%3==0
        assert max(indices)<len(vertices)
        f.write(struct.pack("<3fII",*origin,len(vertices),len(indices)))
        for v in vertices:f.write(v)
        f.write(struct.pack("<%dI"%len(indices),*indices))
        print(name,"vertices",len(vertices),"triangles",len(indices)//3,"offset",origin)
print("ATLAS",atlas.size,"PNG bytes",len(png.getvalue()),"packed bytes",out.stat().st_size)
