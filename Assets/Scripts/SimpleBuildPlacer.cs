using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.VFX;

public class SimpleBuildPlacer : MonoBehaviour
{
    [Header("Camera")] 
    [SerializeField] private Camera _mainCamera;

    [Header("Input Shortcuts")] 
    [SerializeField]private KeyCode _floorKeyCode = KeyCode.Alpha1;
    [SerializeField]private KeyCode _wallKeyCode = KeyCode.Alpha2;
    [SerializeField]private KeyCode _doorKeyCode = KeyCode.Alpha3;
    [SerializeField]private KeyCode _snapKeyCode = KeyCode.Tab;
    
    [Header("Prefabs & Tool")]
    [SerializeField] private SimpleBuildPieceType _placementPieceType = SimpleBuildPieceType.Floor;
    
    [SerializeField] private GameObject _floorTilePrefab;
    [SerializeField] private GameObject _wallTilePrefab;
    [SerializeField] private GameObject _doorTilePrefab;

    [Header("Ground Placement")] 
    [SerializeField] private LayerMask _placementMask; // solid ground / meshes (exclude Socket so rays pass through to hit ground)

    [SerializeField] private float _gridSize = 2.5f;
    [SerializeField] private bool _snapFloorToGrid;

    [Header("Socket Raycasts")]
    [SerializeField] private bool _useSocketSnapping = true; // prefer socket triggers before free placement

    [SerializeField] private LayerMask _socketRaycastMask;
    [SerializeField] private float _socketRaycastDistance = 500f;
    [SerializeField] private float _groundRaycastDistance = 500f;

    [Header("Socket Occupancy")] 
    [SerializeField] private bool _skipSocketIfOccupied = true; // ignore sockets that already have an Occupant reference

    [Header("Preview")] 
    [SerializeField] private Material _previewMaterialValid;
    [SerializeField] private Material _previewMaterialGhost;
    [SerializeField] private float _previewLiftY = 0.02f;

    private GameObject _previewInstance;
    private RaycastHit[] _hitsBuffer;
    private readonly List<SimpleEdgeSocket> _availableSockets = new(8); // Same object can have 4 floor + 4 wall socket components
    private int _placementPieceTypeLastFrame; // Detect Tool change to rebuild preview

    // Temporary Selector
    private GameObject ActivePrefab => _placementPieceType switch
    {
        SimpleBuildPieceType.Wall => _wallTilePrefab,
        SimpleBuildPieceType.Floor => _floorTilePrefab,
        SimpleBuildPieceType.Door => _doorTilePrefab,
        _ => _floorTilePrefab
    };
    
    private void Awake() 
    {
        if(_mainCamera == null)
            _mainCamera = Camera.main;
        
        if(_socketRaycastMask.value == 0)
            _socketRaycastMask = LayerMask.GetMask("Socket");

        if (_placementMask.value == 0)
        {
            var socketLayer = LayerMask.NameToLayer("Socket");
            _placementMask = socketLayer >= 0 ? ~(1 << socketLayer) : ~0; // Exclude socketLayer from Mask
        }
        
        _hitsBuffer = new RaycastHit[16];
        _placementPieceTypeLastFrame = (int)_placementPieceType;
    }

    private void Update()
    {
        HandleInput();

        if (_mainCamera == null || Mouse.current == null) return;
        var mouse = Mouse.current;

        if ((int)_placementPieceType != _placementPieceTypeLastFrame)
        {
            if(_previewInstance != null) 
                Destroy(_previewInstance);

            _previewInstance = null;
            _placementPieceTypeLastFrame = (int)_placementPieceType;
        }

        if (!TryGetPreviewPose(mouse.position.ReadValue(), out var pose, out var validPlacement, out var socketSnap))
        {
            if(_previewInstance != null) 
                _previewInstance.SetActive(false);
            return;
        }

        UpdatePreview(pose, validPlacement);

        if (mouse.leftButton.wasPressedThisFrame && validPlacement)
        {
            Place(ActivePrefab, pose, socketSnap);
        }
    }

    private void HandleInput()
    {
        if (Input.GetKeyDown(_floorKeyCode))
        {
            _placementPieceType = SimpleBuildPieceType.Floor;
        }

        if (Input.GetKeyDown(_wallKeyCode))
        {
            _placementPieceType = SimpleBuildPieceType.Wall;
        }

        if (Input.GetKeyDown(_doorKeyCode))
        {
            _placementPieceType = SimpleBuildPieceType.Door;
        }

        if (Input.GetKeyDown(_snapKeyCode))
        {
            _snapFloorToGrid = !_snapFloorToGrid;
        }
    }

    private void UpdatePreview(Pose pose, bool validPlacement)
    {
        if (_previewInstance == null)
        {
            var prefab = ActivePrefab;
            if (prefab == null) return;
            
            _previewInstance = Instantiate(prefab);
            _previewInstance.hideFlags = HideFlags.DontSave;

            foreach (var c in _previewInstance.gameObject.GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
        }

        var pos = pose.position;
        pos.y += _previewLiftY;
        
        _previewInstance.transform.SetPositionAndRotation(pos, pose.rotation);
        var mat = validPlacement ? _previewMaterialValid : _previewMaterialGhost;
        if (mat == null) return;

        foreach (var r in _previewInstance.transform.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = mat;
        }
    }

    bool TryGetPreviewPose(Vector2 screenPos, out Pose pose, out bool validPlacement,
        out SimpleEdgeSocket socketFromSnap)
    {
        pose = default;
        validPlacement = false;
        socketFromSnap = null;

        var ray = _mainCamera.ScreenPointToRay(screenPos);
        
        // 1. Socket Snapping (early out)
        if (_useSocketSnapping &&
            _socketRaycastMask.value != 0 &&
            TrySnapSocket(ray, out pose, out socketFromSnap))
        {
            validPlacement = true;
            return true;
        }

        // 2. Try raycast hit ground 
        if(Physics.Raycast(ray, out RaycastHit hit, _groundRaycastDistance, _placementMask, QueryTriggerInteraction.Ignore))
        {
            var pos = hit.point;
            if (_placementPieceType == SimpleBuildPieceType.Floor)
            {
                if(_snapFloorToGrid)
                    SnapGrid(ref pos);

                validPlacement = true;
            }

            pose = new Pose(pos, Quaternion.identity);
            return true;
        }
        
        // 3. Fallback to horizontal plane
        if (TryHorizontalPlane(ray, out var point))
        {
            if (_placementPieceType == SimpleBuildPieceType.Floor)
            {
                if(_snapFloorToGrid)
                    SnapGrid(ref point);

                validPlacement = true;
            }

            pose = new Pose(point, Quaternion.identity);
            return true;
        }
        
        return false;
    }
    
    void Place(GameObject prefab, Pose pose, SimpleEdgeSocket socketSnap)
    {
        if (prefab == null) return;
        var placedObject = Instantiate(prefab, pose.position, pose.rotation);
        
        if (socketSnap == null) return;
        var part = placedObject.GetComponent<SimpleBuildPart>();

        if (part != null)
        {
            socketSnap.SetOccupant(part);
        }
    }
    
    void SnapGrid(ref Vector3 position)
    {
        if (_gridSize <= 0f) return;
        position.x = Mathf.Round(position.x / _gridSize) * _gridSize;
        position.z = Mathf.Round(position.z / _gridSize) * _gridSize;
    }

    bool TrySnapSocket(Ray ray, out Pose bestPose, out SimpleEdgeSocket socket)
    {
        bestPose = default(Pose);
        socket = null;

        var hits = Physics.RaycastNonAlloc(ray, _hitsBuffer, _socketRaycastDistance, _socketRaycastMask,
            QueryTriggerInteraction.Collide);

        if (hits <= 0) return false;
        
        var best = float.MaxValue;
        var found = false;

        for (var i = 0; i < hits; i++)
        {
            var hit = _hitsBuffer[i];
            if(hit.collider == null) continue;
            
            _availableSockets.Clear();
            hit.collider.GetComponents(_availableSockets);
            SimpleEdgeSocket edge = null;

            for (var j = 0; j < _availableSockets.Count; j++)
            {
                var trySocket = _availableSockets[j];
                if (trySocket.CanAcceptPart(_placementPieceType))
                {
                    edge = trySocket;
                    break;
                }
            }
            
            if(edge == null) continue;
            if(_skipSocketIfOccupied && edge.IsOccupied) continue;

            var candidate = edge.GetSnapPose();
            
            if(hit.distance < best)
            {
                best = hit.distance;
                bestPose = candidate;
                socket = edge;
                found = true;
            }
        }

        return found;
    }
    
    // Project raycast to Plane - good for non socket parts
    static bool TryHorizontalPlane(Ray ray, out Vector3 hit)
    {
        hit = default;
        if (Mathf.Abs(ray.direction.y) < 1e-5f) return false;
        var t = -ray.origin.y / ray.direction.y;
        if (t < 0f) return false;
        hit = ray.origin + ray.direction * t;
        hit.y = 0f;
        return true;
    }
}
