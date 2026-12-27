namespace EvenMoreRoles;

internal static class TaskCount
{
    /// <summary>Tâches finies et tâches données à un joueur.</summary>
    public static (int Done, int Total) Of(NetworkedPlayerInfo data)
    {
        int done = 0, total = 0;
        if (data.Tasks == null) return (done, total);
        foreach (var task in data.Tasks)
        {
            total++;
            if (task.Complete) done++;
        }

        return (done, total);
    }
}
