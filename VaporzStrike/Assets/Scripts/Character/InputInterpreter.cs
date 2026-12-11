using UnityEngine;

public class InputInterpreter : MonoBehaviour
{
    [SerializeField] private NeoInputReader inputReader;
    [SerializeField] private InputBuffer inputBuffer;

    public bool CheckMove(MoveDefinition move)
    {
        return GetMovePressFrame(move) >= 0;
    }

    public int GetMovePressFrame(MoveDefinition move)
    {
        if (inputReader == null) return -1;
        int buttonFrame =
            inputReader.FindPressedFrame(
                move.button,
                move.buttonWindow
            );

        if (buttonFrame == -1)
        {
            return -1;
        }

        if (move.direction == InputDirection.Neutral)
        {
            return buttonFrame;
        }

        return inputReader.WasDirectionNearFrame(
            move.direction,
            buttonFrame,
            move.directionWindow
        ) ? buttonFrame : -1;
    }

    public bool CheckParry(int buttonWindow)
    {
        return inputReader.WasPressed(
            GameInput.Parry,
            buttonWindow
        );
    }

    public bool CheckGrab(int buttonWindow)
    {
        return inputReader.WasPressed(
            GameInput.Grab,
            buttonWindow
        );
    }

    
    public bool CheckBufferedMove(
        BufferedInput bufferedInput,
        MoveDefinition move)
    {
        if (bufferedInput.button != move.button)
        {
            return false;
        }

        int currentFrame = inputReader.CurrentFrame;

        int framesSinceInput =
            currentFrame - bufferedInput.frame;

        if (framesSinceInput < 0 ||
            framesSinceInput > move.bufferDuration)
        {
            return false;
        }

        if (move.direction == InputDirection.Neutral)
        {
            return true;
        }

        //AI inputs supply the intended direction directly
        //this also works for buffered player inputs because
        //BufferedInput stores the direction at press time
        return bufferedInput.direction == move.direction;
    }


    public bool TryGetMove(
        MoveDefinition[] moves,
        bool grounded,
        out MoveDefinition result)
    {
        result = null;
        if (!inputBuffer.TryGetOldestInput(out BufferedInput buffered))
            return false;

        int bestPriority = -1;
        foreach (MoveDefinition move in moves)
        {
            if (!move || !move.CanUseWhileGrounded(grounded) || !CheckBufferedMove(buffered, move))
                continue;

            int priority = move.GetInputPriority(buffered.direction);
            if (priority <= bestPriority) continue;

            result = move;
            bestPriority = priority;
        }

        if (!result) return false;
        inputBuffer.ConsumeInput(buffered);
        return true;
    }
}