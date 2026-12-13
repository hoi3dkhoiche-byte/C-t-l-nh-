"""add match record and expiry

Revision ID: f3a9c1e7b204
Revises: 2e8e5508fe88
Create Date: 2026-12-13 14:55:00

"""
from alembic import context, op
import sqlalchemy as sa


revision = 'f3a9c1e7b204'
down_revision = '2e8e5508fe88'
branch_labels = None
depends_on = None


def upgrade():
    if context.is_offline_mode():
        existing_cols = set()
        existing_indexes = set()
    else:
        inspector = sa.inspect(op.get_bind())
        existing_cols = {col['name'] for col in inspector.get_columns('matches')}
        existing_indexes = {idx['name'] for idx in inspector.get_indexes('matches')}

    with op.batch_alter_table('matches', schema=None) as batch_op:
        if 'moves_json' not in existing_cols:
            batch_op.add_column(sa.Column('moves_json', sa.Text(), nullable=True))
        if 'record_expires_at' not in existing_cols:
            batch_op.add_column(sa.Column('record_expires_at', sa.DateTime(), nullable=True))
        if 'ix_matches_record_expires_at' not in existing_indexes:
            batch_op.create_index('ix_matches_record_expires_at', ['record_expires_at'], unique=False)


def downgrade():
    if context.is_offline_mode():
        existing_cols = {'moves_json', 'record_expires_at'}
        existing_indexes = {'ix_matches_record_expires_at'}
    else:
        inspector = sa.inspect(op.get_bind())
        existing_cols = {col['name'] for col in inspector.get_columns('matches')}
        existing_indexes = {idx['name'] for idx in inspector.get_indexes('matches')}

    with op.batch_alter_table('matches', schema=None) as batch_op:
        if 'ix_matches_record_expires_at' in existing_indexes:
            batch_op.drop_index('ix_matches_record_expires_at')
        if 'record_expires_at' in existing_cols:
            batch_op.drop_column('record_expires_at')
        if 'moves_json' in existing_cols:
            batch_op.drop_column('moves_json')
