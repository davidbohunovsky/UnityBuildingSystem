using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class SimpleEdgeSocket : MonoBehaviour
{
    [SerializeField] protected Vector3 snapLocalPosition;
    [SerializeField] protected Vector3 snapLocalRotationEuler;
    [SerializeField] protected float triggerRadius = 0.3f;
    [SerializeField] protected string socketLayerName = "Socket";

    private SimpleBuildPart _occupant; // Piece placed on this socked (one way)

    public SimpleBuildPart Occupant => _occupant;
    public bool IsOccupied => _occupant != null;

    public virtual Pose GetSnapPose() => new(GetSnapWorldPosition(),GetSnapLocalRotation());
    protected Vector3 GetSnapWorldPosition() => transform.position + transform.TransformDirection(snapLocalPosition);
    protected Quaternion GetSnapLocalRotation() => transform.rotation * Quaternion.Euler(snapLocalRotationEuler);
    
    public void SetOccupant(SimpleBuildPart part)
    {
        if (part != null && !CanAcceptPart(part.Type)) return;
        if(_occupant == part) return;  
        _occupant = part;
    }
    
    public virtual bool CanAcceptPart(SimpleBuildPieceType pieceType) => false;
    
    private void Awake()
    {
        ApplyLayerAndCollider();
    }

    private void Reset()
    {
        ApplyLayerAndCollider();
    }

    private void OnValidate()
    {
        ApplyLayerAndCollider();
    }

    protected void ApplyLayerAndCollider()
    {
        var layerIndex = LayerMask.NameToLayer(socketLayerName);
        if(layerIndex >= 0) gameObject.layer = layerIndex;
        
        var sc =  gameObject.GetOrAdd<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = triggerRadius;
        sc.center = Vector3.zero;
    }

}
