# The deployments build.ps1 can deploy to, one entry per environment. Copy this file outside
# the repo, fill it in, and pass its path as -DeploymentsPath. It names Octopus projects and
# tenants, which is why the real one is not committed.
#
# An entry's name is what -Environment takes.
@{
    live = @{
        # The Octopus address and API key are the first lines of
        # <SecretsPath>\<SecretsFile>-url.txt and <SecretsPath>\<SecretsFile>-key.txt.
        SecretsFile = 'example-octo'

        # The Octopus space, project, environment and tenant Bump is deployed to.
        Space       = 'Default'
        Project     = 'Bump'
        Environment = 'live'
        Tenant      = 'example'

        # Optional. A folder of logos and favicons for owner themes, relative to this file. It
        # is copied into the Bump.Web package and answers at /themes/.
        ThemesPath  = 'themes'
    }
}
