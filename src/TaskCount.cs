namespace EvenMoreRoles;

internal static class TaskCount
{
    /// <summary>Tâches finies et tâches données à un joueur. Rien si elles ne comptent pas pour les Coéquipiers.</summary>
    public static (int Done, int Total) Of(NetworkedPlayerInfo data) => Roles.RoleTasks.Count(data.PlayerId) ? All(data) : (0, 0);

    /// <summary>Même chose, avec les tâches qui ne comptent pas.</summary>
    public static (int Done, int Total) All(NetworkedPlayerInfo data)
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
