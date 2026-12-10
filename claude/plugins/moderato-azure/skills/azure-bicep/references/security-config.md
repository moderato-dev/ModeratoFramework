# Security and configuration

- Key Vault for secrets/certs; managed certificates for HTTPS; App Configuration per env; user-assigned managed identities.
- VNets/isolation per project.
- Headers (backend + `staticwebapp.config.json`): HSTS, strict CSP with `frame-ancestors`, `Permissions-Policy`, `nosniff`, `Referrer-Policy`.
- CORS: explicit origins per env, never `*`. Rate limiting in-app by default.
