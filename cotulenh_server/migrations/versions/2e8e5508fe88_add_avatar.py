"""add avatar

Revision ID: 2e8e5508fe88
Revises: 28dba2a870e1
Create Date: 2026-12-12 12:30:00

"""
from alembic import op
import sqlalchemy as sa


revision = '2e8e5508fe88'
down_revision = '28dba2a870e1'
branch_labels = None
depends_on = None


def upgrade():
    with op.batch_alter_table('users', schema=None) as batch_op:
        batch_op.add_column(sa.Column('avatar_id', sa.String(length=50), server_default='default', nullable=False))
        batch_op.add_column(sa.Column('avatar_file', sa.String(length=255), nullable=True))


def downgrade():
    with op.batch_alter_table('users', schema=None) as batch_op:
        batch_op.drop_column('avatar_file')
        batch_op.drop_column('avatar_id')