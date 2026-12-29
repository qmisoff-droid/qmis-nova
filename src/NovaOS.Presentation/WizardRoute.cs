namespace NovaOS.Presentation;

public static class WizardRoute
{
    // -1 is the plan, 5 the report. Persist stable step IDs across edits.
    public static int Move(bool[] selected, int step, int direction)
    {
        if(selected.Length!=5 || step is < -1 or > 5 || direction is not (1 or -1))
            throw new ArgumentException();
        for(int i=step+direction;i>=0 && i<5;i+=direction)
            if(selected[i])return i;
        return direction==1 ? 5 : -1;
    }
}
