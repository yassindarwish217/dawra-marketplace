-- Why a store part of an order was cancelled, so the customer can be told: the store rejected it, or did not answer in time.
-- cancel_product_id is the product that ran out.
ALTER TABLE dbo.SubOrder ADD
    cancel_reason VARCHAR(20) NULL CONSTRAINT CK_SubOrder_CancelReason CHECK (cancel_reason IN ('Sold out', 'Too busy', 'Closing', 'No answer')),
    cancel_product_id INT NULL CONSTRAINT FK_SubOrder_CancelProduct REFERENCES dbo.Product(product_id);
