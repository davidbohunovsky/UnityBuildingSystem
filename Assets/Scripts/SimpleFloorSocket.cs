using UnityEngine;

public class SimpleFloorSocket : SimpleEdgeSocket
{
   [SerializeField] private bool _acceptsFloorPieces = true;

   public override bool CanAcceptPart(SimpleBuildPieceType pieceType) =>
      pieceType == SimpleBuildPieceType.Floor && _acceptsFloorPieces;
}
