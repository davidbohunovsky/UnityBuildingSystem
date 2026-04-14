using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleBuildPart : MonoBehaviour
{
    [SerializeField] private SimpleBuildPieceType _pieceType = SimpleBuildPieceType.Floor;
    
    public  SimpleBuildPieceType Type => _pieceType;
    
    public void SetPieceType(SimpleBuildPieceType value) => _pieceType = value;
}
