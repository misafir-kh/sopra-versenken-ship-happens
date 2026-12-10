using System;
using System.Text.Json;
using SopraVersenken.Model;

namespace SopraVersenken.Network;

/// <summary>
/// Builds a schema-compliant <c>LIGHTNING_REQUEST</c> JSON message for one participant's board half.
/// </summary>
public sealed class LightningRequest
{
    public const string ExpectedMessageType = "LIGHTNING_REQUEST";

    /// <summary>
    /// Gets the participant for which this lightning request is issued.
    /// </summary>
    public BoardSide Participant { get; }

    /// <summary>
    /// Gets the width (<c>x</c>) of one board half.
    /// </summary>
    public int BoardWidth { get; }

    /// <summary>
    /// Gets the height (<c>y</c>) of one board half.
    /// </summary>
    public int BoardHeight { get; }

    /// <summary>
    /// Initializes a new <see cref="LightningRequest"/> for the specified participant and board half size.
    /// </summary>
    public LightningRequest(BoardSide participant, int boardWidth, int boardHeight)
    {
        if (boardWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(boardWidth), "Board half width must be positive.");
        }

        if (boardHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(boardHeight), "Board half height must be positive.");
        }

        Participant = participant;
        BoardWidth = boardWidth;
        BoardHeight = boardHeight;
    }

    /// <summary>
    /// Serializes this request into the JSON format required by the lightning server specification.
    /// </summary>
    public string CreateRequest()
    {
        return JsonSerializer.Serialize(new
        {
            messageType = ExpectedMessageType,
            fieldSize = new
            {
                x = BoardWidth,
                y = BoardHeight
            }
        });
    }
}
