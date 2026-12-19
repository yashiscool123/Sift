package app.pwhs.shared.ml

internal fun matchesDomainOrSubdomain(host: String, domain: String): Boolean =
    host == domain || (
        host.length > domain.length &&
            host.endsWith(domain) &&
            host[host.length - domain.length - 1] == '.'
        )
