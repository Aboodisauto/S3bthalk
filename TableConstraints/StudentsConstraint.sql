ALTER TABLE Students
ADD CONSTRAINT Students_CHECKBALANCE CHECK (WalletBalance > 0),
CONSTRAINT Students_StatusCheck CHECK (Status in ('active','banned','pending_otp')),
CONSTRAINT Students_StudentTypeCheck CHECK (StudentType in ('Online','Center'))
