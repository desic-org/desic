using Desic.Testing.Integration.Db;

[assembly: Trait("Type", "Integration")]
[assembly: AssemblyFixture(typeof(SqlServerBasedOnConfig))]