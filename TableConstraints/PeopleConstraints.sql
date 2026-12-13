ALTER TABLE People
ADD CONSTRAINT People_UniqueEmail UNIQUE (Email),
CONSTRAINT People_UniquePhoneNumber UNIQUE (PhoneNumber),
CONSTRAINT People_UniqueNationalNumber UNIQUE (NationalNumber)