/*
 Run manually once per environment, as for SonOfLeo's own database, changing the name for each:
 sonofleo_montecarlo_dev, sonofleo_montecarlo_test, sonofleo_montecarlo_prod.

 drop database sonofleo_montecarlo_dev;
 */

CREATE DATABASE sonofleo_montecarlo_dev
    WITH
    OWNER = postgres
    ENCODING = 'UTF8'
    LC_COLLATE = 'en_US.UTF-8'
    LOCALE_PROVIDER = 'libc'
    CONNECTION LIMIT = -1
    IS_TEMPLATE = False;
