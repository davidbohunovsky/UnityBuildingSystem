using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleWallSocket : SimpleEdgeSocket
{
   [SerializeField] private bool _acceptWallPieces = true;
   [SerializeField] private bool _acceptDoorPieces = true;

   public override bool CanAcceptPart(SimpleBuildPieceType pieceType) => pieceType switch
   {
      SimpleBuildPieceType.Wall => _acceptWallPieces,
      SimpleBuildPieceType.Door => _acceptDoorPieces,
      _ => false
   };
}
