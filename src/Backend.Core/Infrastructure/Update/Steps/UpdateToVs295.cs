using NHibernate;

public class UpdateToVs295
{
    public static void Run(ISession nhibernateSession)
    {
        nhibernateSession
            .CreateSQLQuery("ALTER TABLE setting ADD COLUMN ImagePromptModelId VARCHAR(255) DEFAULT NULL")
            .ExecuteUpdate();
    }
}
