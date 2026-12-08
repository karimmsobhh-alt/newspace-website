CREATE TABLE admin_users (
    id uuid PRIMARY KEY,
    email text NOT NULL UNIQUE,
    password_hash text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    password_changed_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT admin_email_normalized CHECK (email = lower(email))
);

CREATE TABLE admin_sessions (
    token_hash bytea PRIMARY KEY CHECK (octet_length(token_hash) = 32),
    user_id uuid NOT NULL REFERENCES admin_users(id) ON DELETE CASCADE,
    created_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL,
    CONSTRAINT session_expiry CHECK (expires_at > created_at)
);
CREATE INDEX admin_sessions_user_idx ON admin_sessions(user_id);
CREATE INDEX admin_sessions_expiry_idx ON admin_sessions(expires_at);

CREATE TABLE site_content (
    id smallint PRIMARY KEY DEFAULT 1 CHECK (id = 1),
    draft jsonb NOT NULL CHECK (jsonb_typeof(draft) = 'object'),
    draft_version bigint NOT NULL DEFAULT 1 CHECK (draft_version > 0),
    published jsonb NOT NULL CHECK (jsonb_typeof(published) = 'object'),
    published_version bigint NOT NULL DEFAULT 1 CHECK (published_version > 0),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT content_version_order CHECK (published_version <= draft_version)
);

CREATE TABLE content_revisions (
    id uuid PRIMARY KEY,
    version bigint NOT NULL UNIQUE CHECK (version > 0),
    document jsonb NOT NULL CHECK (jsonb_typeof(document) = 'object'),
    published_at timestamptz NOT NULL DEFAULT now(),
    published_by uuid REFERENCES admin_users(id) ON DELETE SET NULL
);
CREATE INDEX content_revisions_published_idx ON content_revisions(published_at DESC);

CREATE TABLE inquiries (
    id uuid PRIMARY KEY,
    name text NOT NULL CHECK (char_length(name) BETWEEN 2 AND 120),
    email text NOT NULL CHECK (char_length(email) BETWEEN 3 AND 254),
    organization text NOT NULL DEFAULT '' CHECK (char_length(organization) <= 180),
    service text NOT NULL CHECK (service IN ('custom-software','modernization','quality-engineering','specialist-teams','ai-data','not-sure')),
    phone text NOT NULL DEFAULT '' CHECK (char_length(phone) <= 40),
    message text NOT NULL DEFAULT '' CHECK (char_length(message) BETWEEN 0 AND 6000),
    locale text NOT NULL CHECK (locale IN ('en','ar')),
    status text NOT NULL DEFAULT 'new' CHECK (status IN ('new','contacted','in-progress','closed')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    notes text NOT NULL DEFAULT '' CHECK (char_length(notes) <= 10000)
);
CREATE INDEX inquiries_created_idx ON inquiries(created_at DESC, id DESC);
CREATE INDEX inquiries_status_idx ON inquiries(status);

CREATE TABLE media (
    id uuid PRIMARY KEY,
    name text NOT NULL CHECK (char_length(name) BETWEEN 1 AND 180),
    content_type text NOT NULL CHECK (content_type IN ('image/jpeg','image/png','image/webp','application/pdf')),
    bytes bytea NOT NULL CHECK (octet_length(bytes) BETWEEN 1 AND 5242880),
    uploaded_at timestamptz NOT NULL DEFAULT now(),
    uploaded_by uuid REFERENCES admin_users(id) ON DELETE SET NULL
);
