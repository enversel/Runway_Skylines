"""Offline converter for our Spitfire_MkIa_LOD2_GearDown.glb. No build dependency."""
import json
from pathlib import Path
import struct
import sys


def convert(source, output):
    glb = source.read_bytes()
    magic, version, size, length, kind = struct.unpack_from("<4sIII4s", glb)
    assert (magic, version, size, kind) == (b"glTF", 2, len(glb), b"JSON")
    doc = json.loads(glb[20:20+length])
    data = glb[28+length:]

    def view(index):
        item = doc["bufferViews"][index]
        assert "byteStride" not in item
        start = item.get("byteOffset", 0)
        return data[start:start+item["byteLength"]]

    def values(index, fmt):
        acc = doc["accessors"][index]
        assert not acc.get("byteOffset") and acc["componentType"] == (5123 if fmt == "H" else 5126)
        result = list(struct.iter_unpack("<"+fmt, view(acc["bufferView"])))
        assert len(result) == acc["count"]
        return result

    png = view(doc["images"][0]["bufferView"])
    nodes = {node["name"]: node for node in doc["nodes"]}
    with output.open("wb") as f:
        f.write(struct.pack("<4sI", b"RSM1", len(png)))
        f.write(png)
        for name in ("Spitfire_MkIa_LOD2", "Propeller", "Gear_L", "Gear_R"):
            node = nodes[name]
            assert "rotation" not in node and "scale" not in node
            x, y, z = node.get("translation", (0, 0, 0))
            primitive, = doc["meshes"][node["mesh"]]["primitives"]
            attrs = primitive["attributes"]
            vertices = values(attrs["POSITION"], "3f")
            normals = values(attrs["NORMAL"], "3f")
            uv = values(attrs["TEXCOORD_0"], "2f")
            indices = [i for i, in values(primitive["indices"], "H")]
            assert max(indices) < len(vertices) == len(normals) == len(uv)
            f.write(struct.pack("<3fII", -x, y, z, len(vertices), len(indices)))
            # Reflect X to keep the nose on Unity +Z. Reverse triangle winding and flip UV V.
            for (x,y,z), (a,b,c), (u,v) in zip(vertices, normals, uv):
                f.write(struct.pack("<8f", -x,y,z,-a,b,c,u,1-v))
            for i in range(0, len(indices), 3):
                a,b,c = indices[i:i+3]
                f.write(struct.pack("<3H", a,c,b))


if __name__ == "__main__":
    convert(Path(sys.argv[1]), Path(__file__).with_name("Spitfire.bytes"))
