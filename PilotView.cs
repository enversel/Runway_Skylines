using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RunwaySkylines
{
    // Original game-only pilot meshes; no saved city entities are created.
    internal sealed class PilotView : IDisposable
    {
        private readonly List<Object> _owned = new List<Object>();
        private GameObject _freefall, _parachute;
        private T Own<T>(T value) where T : Object
        {
            value.hideFlags = HideFlags.HideAndDontSave;
            _owned.Add(value);
            return value;
        }

        private static float Number(string value) =>
            float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

        private GameObject Load(string resource, string name)
        {
            var vertices = new List<Vector3>();
            var colors = new List<string>();
            var faces = new List<List<int>>();
            List<int> current = null;
            using (var stream = typeof(PilotView).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) throw new InvalidDataException("Missing " + resource);
                using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
                using (var reader = new StreamReader(gzip))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 0) continue;
                        if (parts[0] == "v" && parts.Length == 4)
                            vertices.Add(new Vector3(Number(parts[1]), Number(parts[2]), Number(parts[3])));
                        else if (parts[0] == "usemtl" && parts.Length == 2)
                        {
                            int index = colors.IndexOf(parts[1]);
                            if (index < 0)
                            {
                                index = colors.Count;
                                colors.Add(parts[1]);
                                faces.Add(new List<int>());
                            }
                            current = faces[index];
                        }
                        else if (parts[0] == "f" && parts.Length == 4 && current != null)
                        {
                            for (int k = 1; k <= 3; ++k)
                            {
                                int v = int.Parse(parts[k], CultureInfo.InvariantCulture) - 1;
                                if (v < 0 || v >= vertices.Count) throw new InvalidDataException("Pilot mesh face index");
                                current.Add(v);
                            }
                        }
                    }
                }
            }
            if (vertices.Count == 0 || colors.Count == 0) throw new InvalidDataException("Empty " + name);
            var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Unlit/Color");
            if (shader == null) throw new InvalidOperationException("No pilot mesh shader");
            var mesh = Own(new Mesh { name = name });
            if (vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.subMeshCount = faces.Count;
            for (int i = 0; i < faces.Count; ++i) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var materials = new Material[colors.Count];
            for (int i = 0; i < colors.Count; ++i)
            {
                if (colors[i].Length != 8 || !colors[i].StartsWith("C_", StringComparison.Ordinal))
                    throw new InvalidDataException("Pilot material color: " + colors[i]);
                uint rgb = uint.Parse(colors[i].Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var material = Own(new Material(shader));
                var color = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1);
                material.SetColor(material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", color);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .18f);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
                materials[i] = material;
            }
            var item = Own(new GameObject("RunwaySkylines." + name));
            item.SetActive(false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            Mod.Log.Info($"Pilot model {name}: {vertices.Count} vertices, {colors.Count} material groups.");
            return item;
        }

        public void Follow(Vector3 feet, float headingRadians, bool chuteOpen, bool visible, bool landed = false)
        {
            if (!visible)
            {
                if (_freefall != null) _freefall.SetActive(false);
                if (_parachute != null) _parachute.SetActive(false);
                return;
            }
            var model = chuteOpen
                ? (_parachute ?? (_parachute = Load("RunwaySkylines.PilotParachute", "PilotParachute")))
                : (_freefall ?? (_freefall = Load("RunwaySkylines.PilotFreefall", "PilotFreefall")));
            if (_freefall != null) _freefall.SetActive(!chuteOpen);
            if (_parachute != null) _parachute.SetActive(chuteOpen);
            var orientation = Quaternion.Euler(0, headingRadians * Mathf.Rad2Deg, 0);
            if (!chuteOpen && !landed) orientation *= Quaternion.Euler(75f, 0, 0);
            model.transform.SetPositionAndRotation(feet + Vector3.up * .9f, orientation);
        }

        public void Dispose()
        {
            if (_freefall != null) _freefall.SetActive(false);
            if (_parachute != null) _parachute.SetActive(false);
            for (int i = _owned.Count - 1; i >= 0; --i) Object.Destroy(_owned[i]);
            _owned.Clear();
            _freefall = _parachute = null;
        }
    }
}
