using System;
using UnityEngine;

/// <summary>Poses, framings and screen shards of the title screen, written by MainMenuSceneBuilder from the Blender scene.</summary>
public sealed class MainMenuStageData : ScriptableObject
{
    [Serializable]
    public struct Pose
    {
        public string name;
        public float turn;              // Chair and Dante around the vertical, in degrees.
        public Vector3 hips;            // In the space of the rig.
        public Quaternion[] bones;      // Local rotations, in the order of the stage's bone list.
        public Vector3 chair;
        public Quaternion chairTurn;
        public bool openHand;
        [Range(0f, 1f)] public float open, pull; // How much of the screen is loose, and how much of it flows inwards.
        public Vector3 camera, target;
        public float lens, shift;       // Millimetres on a 36 mm wide sensor; fraction of its width.
        [Range(0f, 1f)] public float face; // 0: only the monitor lights him; 1: his face is lit.
    }

    [Serializable]
    public struct Piece
    {
        public Vector3 home, axis;
        public float u, v, grain, phase; // grain < 0 marks a loose scale of the Ico.
    }

    public Pose[] poses = Array.Empty<Pose>();
    public Piece[] pieces = Array.Empty<Piece>();
}
