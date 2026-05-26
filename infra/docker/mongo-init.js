// infra/docker/mongo-init.js
// MongoDB initialization script — runs on first container startup

db = db.getSiblingDB('nexusai');

// ── Create collections with schema validation ─────────────────────────────

db.createCollection('identity.users', {
  validator: {
    $jsonSchema: {
      bsonType: 'object',
      required: ['_id', 'email', 'workspaceId', 'role', 'status', 'createdAt'],
      properties: {
        email: { bsonType: 'string' },
        workspaceId: { bsonType: 'string' },
        role: { enum: ['Owner', 'Admin', 'Member', 'Viewer', 'AIEngineer', 'Developer'] },
        status: { enum: ['Active', 'Suspended', 'PendingVerification'] }
      }
    }
  }
});

db.createCollection('identity.workspaces');
db.createCollection('kb.knowledge_bases');
db.createCollection('kb.documents');
db.createCollection('embeddings.chunks');
db.createCollection('conversations.sessions');
db.createCollection('conversations.messages');
db.createCollection('prompts.templates');
db.createCollection('observability.token_usage');
db.createCollection('outbox.events');

// ── Create indexes ─────────────────────────────────────────────────────────

// Identity indexes
db['identity.users'].createIndex({ email: 1 }, { unique: true });
db['identity.users'].createIndex({ workspaceId: 1 });

// Knowledge base indexes
db['kb.knowledge_bases'].createIndex({ workspaceId: 1, status: 1 });
db['kb.documents'].createIndex({ knowledgeBaseId: 1, status: 1 });
db['kb.documents'].createIndex({ knowledgeBaseId: 1, uploadedAt: -1 });

// Conversation indexes
db['conversations.sessions'].createIndex({ workspaceId: 1, userId: 1, updatedAt: -1 });
db['conversations.messages'].createIndex({ conversationId: 1, createdAt: 1 });

// Prompt template indexes
db['prompts.templates'].createIndex({ workspaceId: 1, name: 1 });

// Observability indexes
db['observability.token_usage'].createIndex({ workspaceId: 1, createdAt: -1 });
db['observability.token_usage'].createIndex({ createdAt: 1 }, { expireAfterSeconds: 7776000 }); // 90 days TTL

// Outbox indexes
db['outbox.events'].createIndex({ processedAt: 1 });
db['outbox.events'].createIndex({ createdAt: 1, processedAt: 1 });

// NOTE: The vector search index on embeddings.chunks must be created
// via MongoDB Atlas UI or Atlas CLI after the collection is created.
// Index spec is documented in docs/05-data-architecture.md

print('✅ NexusAI MongoDB initialization complete');
