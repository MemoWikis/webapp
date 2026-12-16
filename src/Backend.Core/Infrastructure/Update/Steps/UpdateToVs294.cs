using NHibernate;

public class UpdateToVs294
{
    public static void Run(ISession session)
    {
        // BFL is an image model provider, not a text model — remove from text model whitelist
        session.CreateSQLQuery(
            @"DELETE FROM aimodelwhitelist WHERE ModelId = 'flux-2-klein-9b-preview'"
        ).ExecuteUpdate();
    }
}
