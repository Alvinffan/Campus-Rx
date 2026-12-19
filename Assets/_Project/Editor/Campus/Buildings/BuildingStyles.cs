using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Everything a building's exterior builder gets. The root already holds the default greybox
    /// (CampusGreyboxBuilder.BuildBuilding: hollow ground floor + "Upper_Floors" mass if enterable, else "Mass").
    /// A builder may delete or replace those children, but must keep the footprint (spec.size, centred on the
    /// root), the front door at +Z (local z = +spec.size.y / 2, x = 0), and colliders on everything solid.
    /// </summary>
    internal sealed class ExteriorContext
    {
        public Transform root;
        public BuildingSpec spec;
        public float storeyHeight, wallThickness;
        /// <summary>Add every Mesh you create here: they are saved into Scenes/Campus_Meshes.asset with the scene.</summary>
        public List<Mesh> meshes;
        public Material kindMaterial, roof, interiorFloor;
        /// <summary>The default windowed facade material for this kind (tiled 3.2 m bays x 3 m storeys).</summary>
        public Material facade;
    }

    /// <summary>Everything a building's interior builder gets (props, interactions). Building-local space.</summary>
    internal sealed class InteriorContext
    {
        public Transform props;
        public BuildingSpec spec;
        public float w, d, storeyHeight, wallThickness;
        public InteractionBalance balance;
        public SaveService save;
        public GameSession session;
        public Material matProp, matCounter;
        /// <summary>Add every Mesh you create here (may be null: then the mesh stays in the scene).</summary>
        public List<Mesh> meshes;
        /// <summary>Id of the building the player lives in (only that dorm gets the player's room set-up).</summary>
        public string playerDormId;
    }

    /// <summary>Routes each gameplay building to its own builder file in Editor/Campus/Buildings.</summary>
    internal static class BuildingStyles
    {
        public static bool Exterior(ExteriorContext ctx)
        {
            switch (ctx.spec.kind)
            {
                case BuildingKind.Dorm: return DormBuilding.BuildExterior(ctx);
                case BuildingKind.Teaching: return TeachingBuilding.BuildExterior(ctx);
                case BuildingKind.Lab: return LabBuilding.BuildExterior(ctx);
                case BuildingKind.Canteen: return CanteenBuilding.BuildExterior(ctx);
                case BuildingKind.Library:
                case BuildingKind.Museum: return LibraryBuilding.BuildExterior(ctx);
                default: return false;
            }
        }

        public static void Interior(InteriorContext ctx)
        {
            if (!ctx.spec.enterable) return;
            switch (ctx.spec.kind)
            {
                case BuildingKind.Dorm: DormBuilding.BuildInterior(ctx); break;
                case BuildingKind.Teaching: TeachingBuilding.BuildInterior(ctx); break;
                case BuildingKind.Lab: LabBuilding.BuildInterior(ctx); break;
                case BuildingKind.Canteen: CanteenBuilding.BuildInterior(ctx); break;
                case BuildingKind.Library:
                case BuildingKind.Museum: LibraryBuilding.BuildInterior(ctx); break;
            }
        }

        /// <summary>The default: a windowed facade mesh over the upper floors (or the whole mass).</summary>
        public static void DefaultFacadeShell(ExteriorContext ctx)
        {
            var root = ctx.root;
            var upper = root.Find("Upper_Floors");
            float bottom = ctx.storeyHeight;
            if (upper == null) { upper = root.Find("Mass"); bottom = 0f; }
            if (upper == null || !upper.TryGetComponent<MeshRenderer>(out var cubeRenderer)) return;
            cubeRenderer.enabled = false;
            var go = FacadeBox(root, "Facade", ctx.spec.size, bottom, Mathf.Max(1, ctx.spec.floors) * ctx.storeyHeight,
                ctx.facade, ctx.roof, $"Facade_{ctx.spec.id}");
            ctx.meshes.Add(go.GetComponent<MeshFilter>().sharedMesh);
        }

        /// <summary>Rectangular extruded box (walls + flat roof) with metre UVs, so facade textures tile per bay.</summary>
        public static GameObject FacadeBox(Transform parent, string name, Vector2 size, float bottom, float top,
            Material walls, Material roof, string meshName, Vector2 centre = default)
        {
            float hx = size.x * 0.5f + 0.02f, hz = size.y * 0.5f + 0.02f;
            var rect = new List<Vector2>
            {
                centre + new Vector2(-hx, -hz), centre + new Vector2(hx, -hz), centre + new Vector2(hx, hz), centre + new Vector2(-hx, hz),
            };
            var builder = new MeshBuilder();
            builder.AddExtrusion(rect, bottom, top);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = builder.ToMesh(meshName);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { walls, roof };
            go.isStatic = true;
            return go;
        }
    }
}
