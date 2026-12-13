ALTER TABLE Centers
ADD CONSTRAINT Centers_UniqueName UNIQUE (Name),
CONSTRAINT Centers_UniqueAddress UNIQUE (Address)