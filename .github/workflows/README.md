# GitHub Actions

Workflows run manually. After a successful packaging run, the release workflow
keeps that run's Actions artifacts and deletes artifacts from older completed
runs of the same workflow. The artifacts remain subject to their configured
expiration. GitHub Release assets are not changed.
