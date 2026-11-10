/*
 * iDaVIE (immersive Data Visualisation Interactive Explorer)
 * Copyright (C) 2024 IDIA, INAF-OACT
 *
 * This file is part of the iDaVIE project.
 *
 * iDaVIE is free software: you can redistribute it and/or modify it under the terms 
 * of the GNU Lesser General Public License (LGPL) as published by the Free Software 
 * Foundation, either version 3 of the License, or (at your option) any later version.
 *
 * iDaVIE is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; 
 * without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR 
 * PURPOSE. See the GNU Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License along with 
 * iDaVIE in the LICENSE file. If not, see <https://www.gnu.org/licenses/>.
 *
 * Additional information and disclaimers regarding liability and third-party 
 * components can be found in the DISCLAIMER and NOTICE files included with this project.
 *
 */
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LineRenderer
{
    public class LineShape
    {
        public Transform Parent;
        public bool Active { get; private set; }
        private bool _addedToRenderer;

        public virtual Color Color
        {
            get => _color;
            set => _color = value;
        }

        protected Color _color;
        public bool Destroyed { get; private set; }

        public void Destroy()
        {
            Destroyed = true;
            if (Mesh)
            {
                UnityEngine.Object.Destroy(Mesh);
                Mesh = null;
            }
        }

        public virtual void Activate()
        {
            Active = true;
            if (!_addedToRenderer)
            {
                _addedToRenderer = true;
                WorldSpaceLineRenderer.Instance.AddShape(this);
            }
        }

        public virtual void Deactivate()
        {
            Active = false;
        }

        // Appends line segments (vertex pairs) in the shape's local space and a colour per vertex
        public virtual void BuildLines(List<Vector3> vertices, List<Color> colors)
        {
        }

        public Mesh Mesh;
    }

    public class PolyLine : LineShape
    {
        public List<Vector3> Vertices;
        public bool DiscreteLines;

        public override void BuildLines(List<Vector3> vertices, List<Color> colors)
        {
            if (Vertices == null || Vertices.Count < 2)
            {
                return;
            }

            int step = DiscreteLines ? 2 : 1;
            for (int i = 0; i + 1 < Vertices.Count; i += step)
            {
                vertices.Add(Vertices[i]);
                vertices.Add(Vertices[i + 1]);
                colors.Add(_color);
                colors.Add(_color);
            }
        }
    }

    public class CuboidLine : LineShape
    {
        public float Height = 1;
        public float Width = 1;
        public float Depth = 1;

        public Vector3 Bounds
        {
            get => new Vector3(Width, Height, Depth);
            set
            {
                Width = value.x;
                Height = value.y;
                Depth = value.z;
            }
        }
        
        public Vector3 Center = Vector3.zero;
        private readonly Color[] _perLineColours = new Color[12];

        // Vertex index pairs for the 12 edges, in the same order as the per-line colours
        private static readonly int[] EdgeIndices =
        {
            0, 1, 1, 2, 2, 3, 3, 0,
            4, 5, 5, 6, 6, 7, 7, 4,
            0, 4, 1, 5, 2, 6, 3, 7
        };

        public void SetExtent(Vector3 vMin, Vector3 vMax)
        {
            Center = (vMin + vMax) / 2;
            Width = Math.Abs(vMin.x - vMax.x);
            Height = Math.Abs(vMin.y - vMax.y);
            Depth = Math.Abs(vMin.z - vMax.z);
        }

        public override Color Color
        {
            get => _color;
            set
            {
                _color = value;
                for (int i = 0; i < 12; i++)
                {
                    _perLineColours[i] = value;
                }
            }
        }

        public void SetColor(Color color, int index)
        {
            if (index >= 0 && index < 12)
            {
                _perLineColours[index] = color;
            }
        }

        public override void BuildLines(List<Vector3> vertices, List<Color> colors)
        {
            var offsets = new Vector3(Width, Height, Depth) / 2;
            Vector3[] corners =
            {
                // Front face, clockwise from bottom left
                Center + new Vector3(-offsets.x, -offsets.y, +offsets.z),
                Center + new Vector3(-offsets.x, +offsets.y, +offsets.z),
                Center + new Vector3(+offsets.x, +offsets.y, +offsets.z),
                Center + new Vector3(+offsets.x, -offsets.y, +offsets.z),
                // Back face, clockwise from bottom left
                Center + new Vector3(-offsets.x, -offsets.y, -offsets.z),
                Center + new Vector3(-offsets.x, +offsets.y, -offsets.z),
                Center + new Vector3(+offsets.x, +offsets.y, -offsets.z),
                Center + new Vector3(+offsets.x, -offsets.y, -offsets.z),
            };

            for (int line = 0; line < 12; line++)
            {
                vertices.Add(corners[EdgeIndices[2 * line]]);
                vertices.Add(corners[EdgeIndices[2 * line + 1]]);
                colors.Add(_perLineColours[line]);
                colors.Add(_perLineColours[line]);
            }
        }
    }

    public class WorldSpaceLineRenderer : MonoBehaviour
    {
        private static WorldSpaceLineRenderer _instance;
        private static Material _lineMaterial;
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _indices = new List<int>();

        static void CreateLineMaterial()
        {
            if (_lineMaterial)
            {
                return;
            }

            _lineMaterial = new Material(Shader.Find("IDIA/WorldSpaceLines"));
            _lineMaterial.hideFlags = HideFlags.HideAndDontSave;
        }

        public static WorldSpaceLineRenderer Instance
        {
            get
            {
                if (!_instance)
                {
                    var gameObject = new GameObject
                    {
                        name = "WorldSpaceLineRendererObject"
                    };
                    _instance = gameObject.AddComponent<WorldSpaceLineRenderer>();
                }

                return _instance;
            }
        }

        private List<LineShape> _shapes = new List<LineShape>();

        public void AddShape(LineShape lineShape)
        {
            _shapes.Add(lineShape);
        }

        private void PurgeDestroyedLines()
        {
            bool requiresRebuild = false;
            foreach (var ls in _shapes)
            {
                if (ls.Destroyed)
                {
                    requiresRebuild = true;
                    break;
                }
            }

            if (requiresRebuild)
            {
                var newShapes = new List<LineShape>();
                foreach (var ls in _shapes)
                {
                    if (!ls.Destroyed)
                    {
                        newShapes.Add(ls);
                    }
                }

                _shapes = newShapes;
            }
        }

        // Lines are submitted as meshes with RenderMesh, which works in any render pipeline (immediate-mode GL does not)
        private void LateUpdate()
        {
            PurgeDestroyedLines();

            CreateLineMaterial();
            var renderParams = new RenderParams(_lineMaterial);

            foreach (var shape in _shapes)
            {
                // Skip deactivated lines and empty lines
                if (!shape.Active || shape.Destroyed)
                {
                    continue;
                }

                _vertices.Clear();
                _colors.Clear();
                shape.BuildLines(_vertices, _colors);
                if (_vertices.Count < 2)
                {
                    continue;
                }

                if (!shape.Mesh)
                {
                    shape.Mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    shape.Mesh.MarkDynamic();
                }

                _indices.Clear();
                for (int i = 0; i < _vertices.Count; i++)
                {
                    _indices.Add(i);
                }

                var mesh = shape.Mesh;
                mesh.Clear();
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colors);
                mesh.SetIndices(_indices, MeshTopology.Lines, 0);
                mesh.RecalculateBounds();

                var matrix = shape.Parent ? shape.Parent.localToWorldMatrix : transform.localToWorldMatrix;
                Graphics.RenderMesh(renderParams, mesh, 0, matrix);
            }
        }

        public void OnDestroy()
        {
            foreach (var ls in _shapes)
            {
                ls.Destroy();
            }

            _shapes.Clear();
        }
    }
}